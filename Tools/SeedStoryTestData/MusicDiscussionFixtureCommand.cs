using Microsoft.EntityFrameworkCore;
using Mizon.Database;
using Mizon.Database.Entities;
using Mizon.Server.Logic.Operations.Musics;

internal static class MusicDiscussionFixtureCommand
{
    private static readonly Guid[] CommentIds =
    [
        new("a20305dd-1911-414b-878a-202612080101"),
        new("a20305dd-1911-414b-878a-202612080102"),
        new("a20305dd-1911-414b-878a-202612080103"),
        new("a20305dd-1911-414b-878a-202612080104"),
        new("a20305dd-1911-414b-878a-202612080105"),
        new("a20305dd-1911-414b-878a-202612080106"),
        new("a20305dd-1911-414b-878a-202612080107")
    ];

    internal static async Task RunAsync()
    {
        var options = new DbContextOptionsBuilder<MizonDatabaseContext>()
            .UseSqlServer("Server=localhost;Database=Mizon;Trusted_Connection=True;TrustServerCertificate=True").Options;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var token = timeout.Token;
        await using var database = new MizonDatabaseContext(options);
        var track = await database.Musics.AsNoTracking().Where(music => music.IsActive &&
            (music.PersianTitle == "آرزومه" || music.PersianTitle == "ارزومه" || music.Title == "آرزومه" || music.Title == "ارزومه"))
            .Select(music => new { music.Id, music.PublicId }).SingleOrDefaultAsync(token)
            ?? throw new InvalidOperationException("The active Arezoomeh fixture track was not found.");

        await using var transaction = await database.Database.BeginTransactionAsync(token);
        var existing = await database.MusicComments.Where(comment => CommentIds.Contains(comment.PublicId)).ToListAsync(token);
        if (existing.Any(comment => comment.MusicId != track.Id) || existing.Count != 0 && existing.Count != CommentIds.Length)
            throw new InvalidOperationException("The discussion sample IDs are already in use or incomplete.");

        if (existing.Count == 0)
        {
            string[] names = ["آرین", "نیلوفر", "سام"];
            var authors = new Client[names.Length];
            for (var index = 0; index < authors.Length; index++)
            {
                var username = $"story_test_{index + 1:00}";
                authors[index] = await database.Clients.FirstOrDefaultAsync(
                    client => client.ClientUsernames.Any(item => item.Username == username), token)
                    ?? new Client { FirstName = names[index], LastName = "نمونه" };
            }

            var duration = await database.MusicFiles.AsNoTracking().Where(file => file.MusicId == track.Id)
                .MaxAsync(file => (TimeSpan?)file.Duration, token);
            var position = TimeSpan.FromSeconds(16);
            var samples = new (int? Parent, int Author, string Text, TimeSpan? Position)[]
            {
                (null, 0, "نمونهٔ گفتگو · شروع این آهنگ خیلی نرم وارد بخش اصلی می‌شود.", duration >= position ? position : null),
                (0, 1, "من هم تغییر ریتم بعد از این قسمت را دوست داشتم.", null),
                (1, 2, "اگر با هدفون گوش بدهی، جزئیات سازها اینجا واضح‌تر است.", null),
                (2, 0, "درست می‌گویی. دوباره گوش کردم و تفاوتش را شنیدم.", null),
                (0, 2, "من بیشتر از پایان آرامش لذت بردم.", null),
                (null, 1, "نمونهٔ گفتگو · تنظیم این نسخه فضای متفاوتی دارد.", null),
                (5, 0, "به‌خصوص وقتی صدای خواننده تنها می‌ماند.", null)
            };
            var comments = new MusicComment[samples.Length];
            for (var index = 0; index < comments.Length; index++)
            {
                var sample = samples[index];
                comments[index] = new MusicComment
                {
                    PublicId = CommentIds[index], MusicId = track.Id, Client = authors[sample.Author],
                    ParentMusicComment = sample.Parent is int parent ? comments[parent] : null,
                    Text = sample.Text, Timestamp = sample.Position
                };
                database.MusicComments.Add(comments[index]);
            }
            await database.SaveChangesAsync(token);
        }

        var operation = new MusicCommentsOperation(database);
        for (var depth = 1; depth <= 3; depth++)
        {
            var response = await operation.HandleAsync(new()
            {
                Content = new() { MusicPublicId = track.PublicId, ParentMusicCommentPublicId = CommentIds[depth - 1], PageSize = 10 }
            }, null, token);
            if (response.Content?.MusicComments.Any(comment => comment.PublicId == CommentIds[depth] &&
                comment.ParentMusicCommentPublicId == CommentIds[depth - 1]) != true)
                throw new InvalidOperationException($"The API could not read sample reply depth {depth}.");
        }

        await transaction.CommitAsync(token);
        Console.WriteLine(existing.Count == 0
            ? "Inserted two root comments and five replies for Arezoomeh; the API read all three nested levels."
            : "The Arezoomeh samples already exist; the API read all three nested levels.");
    }
}
