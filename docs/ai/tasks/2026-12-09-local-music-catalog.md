# Local music catalog audio delivery

- Status: complete
- Owner: Codex
- Date: 2026-12-09
- Repository and branch: Mizon.Server.API, `codex/local-catalog-mp3`
- Base commit: `d97436997db8751b8ad2e87271c24ec5ea96b009`
- Related repositories: Mizon.Database at `aced948` for EF verification. The existing SDK and clients retain their current contracts.
- Owned areas: server catalog root, registered MP3 content type, local-media diagnostics, and one new track in the development database.

## Request and acceptance criteria

Add Mansour's studio recording of Arezoomeh as a separate active track in the
development catalog with its album cover, documented credits, waveform and
vocal/instrumental mix. Preserve the existing song and its relationships. Serve
locally provisioned audio through the authenticated media endpoint with ranges.

## Implementation and decisions

The built-in content roots include `App_Data/MusicCatalog` below the server
content root. Provision the files separately on each host. The registered
`file:` URI identifies the provisioned asset. MP3 uses `audio/mpeg` and FLAC uses
`audio/flac`. Both formats inherit the existing registration, root, size
and reparse-point checks.
The API route, authorization, range handling and uncached binary response
policy are unchanged.

The local database was updated with EF Core. The track is tied to the
[digital release](https://music.apple.com/us/song/285755471), track four of
Farari. The cover comes from the
[artist's album page](https://mansourmusic.com/farari-fugitive/).
[The artist's credited post](https://pictame.com/en/discover/hashtag/%D8%A7%D9%87%D9%86%DA%AF-%D9%85%D9%86%D8%B5%D9%88%D8%B1-%D8%A7%D8%B1%D8%B2%D9%88%D9%85%D9%87)
identifies Mansour (vocals and composition), Babak Rouzbeh (lyrics),
Manouchehr Cheshmazar (arrangement), and Koji Zadori (video).
Taraneh Enterprises is the digital release label and music publisher.

The two FLAC stems derive from HTDemucs on the full verified recording. Both
share the source stereo sample count and use a shared gain to avoid clipping;
adding them reconstructs the source at that gain. Keep the four media assets
outside Git. Their registered length and SHA-256 are required for verification.

### Timed text and contributor portraits

[LRCLIB record 11809994](https://lrclib.net/api/get/11809994) matches the
studio album and duration. EF imported 26 Persian lines against that file's
SHA-256. The first line at 27.15 seconds matches the vocal onset, and the empty
terminal marker at 137.63 seconds supplies the final end time. The existing
lyrics operations returned the complete ordered timeline without word cues.

The existing contributor and media operations returned three verified
public portraits. The image files are provisioned with the local catalog.

- [Mansour, Broward Center/The Parker](https://www.parkerplayhouse.com/events/detail/mansour-jafari-2025).
- [Manouchehr Cheshmazar, Leila Kasra archive](https://lilakasra.com/manouchehr-cheshmazar).
- [Koji Zadori, Danialbehzadi via Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Koji.Zadori.jpg).
  The original photo is unchanged and licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

Babak Rouzbeh still needs a verifiable public portrait.

### Word timing from the studio master

On 2026-12-09 the development catalog received 121 word intervals across
22 of the 26 Persian lines. The source recording was verified against its
registered SHA-256. The downloaded models ran locally against that recording
and its sample-aligned vocal stem. [Parseh Persian CTC](https://huggingface.co/parseh/aligner-fa)
and [OmniASR CTC](https://huggingface.co/Cis-Labs/omniasr-ctc-300m-forced-aligner)
provided acoustic boundaries on a 20 ms frame grid. A separate Whisper
transcription served as a phrase-level check. The original LRC supplies the
line order and approximate anchor windows.

The selected starts differed from the independent OmniASR vocal alignment
by a median of 0 ms and 90th percentile of 60 ms. This measures agreement
between models. The four repeated nonlexical captions remain line-timed
because the acoustic evidence did not support reliable word boundaries.
The line text was preserved. Three line intervals had their edges adjusted
to keep adjacent confirmed words within the corresponding line.

The EF Core import ran in one transaction against the existing lyric for
this recording. A second read confirmed 121 ordered intervals through
the existing MusicLyricLine operation, and the earlier catalog entry was
checked separately. The Windows header derives estimated character timing
from the stored word intervals. Visual playback was not exercised. The
database rows, raw lyrics, model weights and audio remain local.

## Validation

| Environment | Result | Limits |
| --- | --- | --- |
| .NET 11 Release API diagnostics | Authenticated MP3 and FLAC byte ranges, content types, anonymous rejection, existing validation and cache checks passed | Synthetic HTTP credentials and registered media |
| Development SQL Server, EF Core | New active track, Persian pop metadata, five role credits, cover and file hashes verified. The actual catalog and mix operations returned both FLAC assets. The existing track matched the pre-import snapshot | Local catalog change |
| FFmpeg and official digital preview | Full decode, 2:32.45, stereo MP3 at 44.1 kHz and 256 kbps, 3,050 waveform frames, matching official preview | WinUI playback and device audio were not tested |
| HTDemucs and PCM comparison | Both FLACs decode to 6,723,072 stereo frames. The maximum source reconstruction error was 2.38e-7 at the shared gain | Separation was inferred from the studio mix |

## Handoff

The running API process loads the new catalog root and audio content types on
its next normal launch. Keep media on the API host and use the registered
public IDs when verifying playback. The catalog import does not introduce
client controls or MCP operations.

## Publication

Only the server delivery code, diagnostics and handoff are tracked. The
development database and the media payload are local to the API host.
