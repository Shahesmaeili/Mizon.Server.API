# Voice conversion without a pre-rendered mix

The local conversion worker writes a timeline-aligned converted vocal FLAC.
The original instrumental media is linked from the source recording. The
variant's MusicFile uses the vocal media as its required media reference and
also attaches it as the vocal stem. The original recording remains the master.

GET /Musics/MusicVoiceVariants retains its response shape. Existing records
retain their legacy mix ID. For vocal-only records the legacy MixMediaPublicId
is Guid.Empty. Clients must use VocalsMediaPublicId and InstrumentalMediaPublicId
to play vocal-only variants. Deploy a stem-capable client before creating new
variants for users of that client.

No schema migration or cleanup of previously generated files is required.
The catalog tool builds on .NET 11. The conversion and publication paths were
not rerun against the live database.
