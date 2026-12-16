namespace Mizon.Server.Logic.Responses.Musics;

public sealed record MusicVoiceVariantsResponse(MusicVoiceVariantItem[] Items) : IApiResponse;

public sealed record MusicVoiceVariantItem(Guid PublicId, Guid ModelVersionPublicId, Guid PersonPublicId,
    string Name, Guid MixMediaPublicId, Guid VocalsMediaPublicId, Guid InstrumentalMediaPublicId);
