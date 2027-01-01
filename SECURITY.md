# Security

Please [report a vulnerability privately on GitHub](https://github.com/aFlamee/volumemixer/security/advisories/new). Keep sensitive details out of public issues and pull requests.

Include the Mixer version, Windows build, affected feature, and the smallest steps that reproduce the problem. Remove usernames, private tab titles, URLs, and audio recordings from any attachments.

Security fixes target the latest release. Download builds from [GitHub Releases](https://github.com/aFlamee/volumemixer/releases) and load the Helium extension only from a copy you trust.

## What stays on your computer

Mixer stores settings and temporary volume recovery data under `%LOCALAPPDATA%\Volumemixer`. App boost processes audio in memory. It does not record audio to disk.

The optional extension can run on HTTP and HTTPS pages. It sends playback metadata to the local native host. That host accepts the bundled extension ID and connects to a named pipe restricted to the current Windows user. The manifest contains a public key to keep the extension ID stable.
