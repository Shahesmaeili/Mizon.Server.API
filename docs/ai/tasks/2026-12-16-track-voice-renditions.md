# Shared converted track voices

The authenticated GET /Musics/MusicVoiceVariants uses the validated track
summary route. It returns up to 32 completed, playable renditions, keeps the
latest ready version per model, and excludes the track's credited vocalists.
The server cache is account/session scoped for 15 seconds and the SDK cap
is 8 seconds. Publication is an offline development operation. The short cache
deadline bounds readiness visibility across workers and restarts.

LocalVoiceCatalog attaches verified whole source files, registers a model
with full single-singer vocal-source IDs, and publishes shared mix and vocals
with the original instrumental media ID. Invoke-VoiceVariant.ps1 claims the
database's one conversion row before running inference, validates file duration,
and publishes the row only after both outputs are present. Failed workers release
the row through the explicit fail action. A terminated worker can be marked
failed by the operator after confirming it is no longer running.
Train-VoiceModel.ps1 uses the supplied Applio Python environment offline.
Complete vocal files are the inputs and database lineage. Any frame sizing
inside the trainer stays internal to the engine.

Verification includes x64 server build, request-validation/cache diagnostics,
and the isolated SQL Server test for ready outputs, vocalist exclusion,
pending versions, and canonical playback. Live training/output quality
and app interaction must be verified separately.
