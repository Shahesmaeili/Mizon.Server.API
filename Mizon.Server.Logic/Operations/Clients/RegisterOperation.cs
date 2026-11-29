using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;

namespace Mizon.Server.Logic.Operations.Clients;

public sealed partial class RegisterOperation(MizonDatabaseContext mizonDatabaseContext)
    : IApiOperation<RegisterRequest, RegisterResponse>
{
    public async Task<BaseApiResponse<RegisterResponse>> HandleAsync(
        BaseApiRequest<RegisterRequest> request,
        RequestMetadata? requestMetadata,
        CancellationToken cancellationToken)
    {
        if (request.Content is not { } input)
            return new() { Error = InvalidInput(OperationErrorLocalization.RegistrationRequired) };
        if (ValidateInput(input, out var username, out var email) is { } validationError)
            return new() { Error = validationError };
        if (!HasValidDeviceInformation(requestMetadata) || requestMetadata.OsVersion is not { } osVersion)
            return Failure(1000, "Not valid request.", OperationErrorLocalization.DeviceInformationRequired);

        var platformVersionId = await mizonDatabaseContext.PlatformVersions
            .AsNoTracking()
            .Where(c => c.PublicId == requestMetadata.PlatformVersion)
            .Select(c => (short?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (platformVersionId is null)
            return Failure(1000, "Not valid request.", "The PlatformVersion not valid.");

        if (mizonDatabaseContext.Database.CurrentTransaction is { } currentTransaction)
        {
            if (currentTransaction.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable)
                throw new InvalidOperationException("Registration requires a serializable transaction.");
            return await SaveRegistrationAsync(input, requestMetadata, osVersion, platformVersionId.Value,
                username, email, cancellationToken);
        }

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await SaveRegistrationAsync(input, requestMetadata, osVersion, platformVersionId.Value,
                    username, email, cancellationToken);
            }
            catch (Exception exception) when (IsRegistrationConflict(exception))
            {
                cancellationToken.ThrowIfCancellationRequested();
                mizonDatabaseContext.ChangeTracker.Clear();
                if (attempt == 3)
                    return Failure(OperationErrorCodes.Clients.RegistrationTemporarilyUnavailable,
                        "Registration temporarily unavailable", "Please try again shortly.");
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(15, 36) * (attempt + 1)), cancellationToken);
            }
        }
    }

    private async Task<BaseApiResponse<RegisterResponse>> SaveRegistrationAsync(RegisterRequest input,
        RequestMetadata requestMetadata, Version osVersion, short platformVersionId, string username, string email,
        CancellationToken cancellationToken)
    {
        // Serializable reads protect missing active identifiers until the account graph commits.
        await using var transaction = mizonDatabaseContext.Database.CurrentTransaction is null
            ? await mizonDatabaseContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var usernameExists = await mizonDatabaseContext.ClientUsernames
            .AsNoTracking()
            .Where(c => c.Username == username)
            .Where(c => c.IsActive)
            .AnyAsync(cancellationToken);
        if (usernameExists)
            return Failure(OperationErrorCodes.Clients.UsernameUnavailable, "Registration failed", "This username is already in use.");

        var emailExists = await mizonDatabaseContext.ClientEmails
            .AsNoTracking()
            .Where(c => c.Email == email)
            .Where(c => c.IsActive)
            .AnyAsync(cancellationToken);
        if (emailExists)
            return Failure(OperationErrorCodes.Clients.EmailUnavailable, "Registration failed", "This email address is already in use.");

        cancellationToken.ThrowIfCancellationRequested();
        var salt = RandomNumberGenerator.GetBytes(16);
        // Do not trim or normalize passwords: this must match LoginOperation exactly.
        var passwordHash = Rfc2898DeriveBytes.Pbkdf2(input.Password, salt, 100000, HashAlgorithmName.SHA256, 32);
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var session = new ClientSession
        {
            PublicId = Guid.CreateVersion7(),
            PlatformVersionId = platformVersionId,
            OsVersion = osVersion.ToString(),
            DeviceIdentifier = requestMetadata.DeviceIdentifier!,
            DeviceName = requestMetadata.DeviceName!,
            DeviceUsername = requestMetadata.DeviceUsername!,
            DeviceModel = requestMetadata.DeviceModel!,
            RefreshTokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken))),
            LastSeenDateTime = DateTimeOffset.UtcNow
        };
        if (requestMetadata.IpAddress is { Length: > 0 } ipAddress)
            session.ClientSessionIps.Add(new() { IpAddress = ipAddress });

        var client = new Client
        {
            PublicId = Guid.CreateVersion7(),
            FirstName = input.FirstName.Trim(),
            LastName = input.LastName.Trim(),
            ClientUsernames = [new() { PublicId = Guid.CreateVersion7(), Username = username, IsActive = true }],
            ClientEmails = [new() { PublicId = Guid.CreateVersion7(), Email = email, IsActive = true, IsVerified = false }],
            ClientPasswords = [new() { Salt = salt, PasswordHash = passwordHash, IsActive = true }],
            ClientSessions = [session]
        };

        mizonDatabaseContext.Clients.Add(client);
        await mizonDatabaseContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return new()
        {
            Content = new()
            {
                ClientId = client.Id,
                ClientPublicId = client.PublicId,
                SessionPublicId = session.PublicId,
                RefreshToken = refreshToken
            }
        };
    }

    private static bool IsRegistrationConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is SqlException { Number: 1205 or 1222 })
                return true;
        return false;
    }

    internal static BaseApiError? ValidateInput(RegisterRequest? content, out string username, out string email)
    {
        username = string.Empty;
        email = string.Empty;
        if (content is null)
            return InvalidInput(OperationErrorLocalization.RegistrationRequired);

        var firstName = content.FirstName?.Trim();
        var lastName = content.LastName?.Trim();
        if (!IsNameValid(firstName) || !IsNameValid(lastName))
            return InvalidInput(OperationErrorLocalization.RegistrationName);

        // Bound identifiers before normalization as well as afterwards.
        if (string.IsNullOrWhiteSpace(content.Username) || content.Username.Length > 128)
            return InvalidInput(OperationErrorLocalization.RegistrationUsername);
        if (string.IsNullOrWhiteSpace(content.EmailAddress) || content.EmailAddress.Length > 256)
            return InvalidInput(OperationErrorLocalization.RegistrationEmail);
        if (content.Password is null || content.Password.Length is < 8 or > 128)
            return InvalidInput(OperationErrorLocalization.RegistrationPassword);

        if (!Utf16.IsValid(content.Username) || !Utf16.IsValid(content.EmailAddress))
            return InvalidInput(OperationErrorLocalization.RegistrationInvalidCharacters);

        try
        {
            username = content.Username.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            email = content.EmailAddress.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return InvalidInput(OperationErrorLocalization.RegistrationInvalidCharacters);
        }

        if (username.Length is < 3 or > 32 || username.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '.'))
            return InvalidInput(OperationErrorLocalization.RegistrationUsername);
        if (email.Length > 128 || email.Any(c => !char.IsAscii(c) || char.IsWhiteSpace(c) || char.IsControl(c)) ||
            !EmailAddressPattern().IsMatch(email) ||
            !MailAddress.TryCreate(email, out var mailAddress) ||
            !string.Equals(mailAddress.Address, email, StringComparison.OrdinalIgnoreCase))
            return InvalidInput(OperationErrorLocalization.RegistrationEmail);

        return null;
    }

    internal static bool HasValidDeviceInformation([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] RequestMetadata? metadata) =>
        metadata?.PlatformVersion is Guid platform && platform != Guid.Empty && metadata.OsVersion is not null
        && metadata.OsVersion.ToString().Length <= 16
        && IsDeviceValueValid(metadata.DeviceIdentifier) && IsDeviceValueValid(metadata.DeviceName)
        && IsDeviceValueValid(metadata.DeviceUsername) && IsDeviceValueValid(metadata.DeviceModel);


    private static bool IsNameValid(string? value) =>
        value is { Length: > 0 and <= 60 } && !value.Any(char.IsControl);

    private static bool IsDeviceValueValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 128;

    [GeneratedRegex(@"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailAddressPattern();

    private static BaseApiError InvalidInput(string details) =>
        new() { Code = OperationErrorCodes.Clients.InvalidRegistration, Details = details };

    private static BaseApiResponse<RegisterResponse> Failure(int code, string title, string details) => new()
    {
        Error = new() { Code = code, Title = title, Details = details }
    };
}
