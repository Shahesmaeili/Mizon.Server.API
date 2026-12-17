# Safar structure

The source is the original Safar MP3 linked to the Paricheh recording.
all-in-one-infer 3.1.0 with harmonix-all produced 20 contiguous ranges.
The seed preserves the model labels, including an internal start prediction.
The final boundary is clipped from 376310 to 376308 milliseconds to match
the recorded duration. Labels are model predictions.

Run MusicFileAnalysis with --seed-safar-structure for a read-only comparison,
or add --apply to insert missing ranges through EF Core. The operation matches
the track and the exact source SHA-256 and rejects conflicting existing rows.
The existing cached route serves new rows after its current deadline expires.
