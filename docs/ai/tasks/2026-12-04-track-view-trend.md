# Track view trend

GET /Musics/MusicViewTrend requires a nonempty MusicPublicId and exactly one
Period value. The supported periods are daily (24 rolling hourly buckets),
monthly (30 calendar-day buckets), and yearly (12 calendar-month buckets),
including the current partial bucket. Bucket starts use UTC. Only active
tracks are queryable. The result is a fixed-size aggregate with zero-filled
gaps and play/comment totals for the same interval.

The chart counts stored MusicViews. The current write operation records at
most one view per track, account and platform version in normal use.
MusicPlays are separate playback IDs and support repeat listens. The endpoint
does not create new activity or telemetry rows.

The server caches an aggregate by track and period for 30 seconds after
authentication. The .NET SDK retains it for at most 15 seconds and honors
the server's absolute deadline. Existing view, play and comment domains
invalidate the trend. The database migration replaces the foreign-key index
with a composite track/time key for bounded scans.

The isolated HTTP suite verifies invalid input, operation resolution and
cache invalidation. The LocalDB fixture verifies all three groupings, gap
fill, exclusion of other tracks and future rows, and aggregate counts.
The new index was reviewed and checked for model drift. Running the
migration on a shared database is a deployment operation.
