# MetaX for Jellyfin

MetaX is a Jellyfin `12.x` metadata and image plugin for the
[metaX backend](https://github.com/strange-dragon/metaX). It provides movie
search and detail metadata, actor metadata, primary/thumb/backdrop images, and
Person images from a MetaTube-compatible backend.

The plugin runs inside Jellyfin and talks to a separately deployed metaX
backend. Provider cookies remain in the plugin and are sent only to the
configured backend for the duration of a request.

```text
Jellyfin library
  └─ MetaX plugin
       └─ metaX backend
            └─ metaX server engine + providers
```

## Compatibility

| Component | Version |
| --- | --- |
| Jellyfin | `12.x` |
| Plugin | `0.2.0.3` |
| metaX backend | `0.1.0+` (MetaTube-compatible `/v1` API) |
| Plugin target ABI | `12.0.0.0` |
| Target framework | `net10.0` |

This plugin does not target Jellyfin `10.11`. The current build is smoke-tested
on Jellyfin `12.2`.

## Features

- Movie search, movie detail, and primary/thumb/backdrop image providers.
- Movie metadata for `Movies` / `Mixed content` libraries and series metadata
  for `Shows` libraries, including artwork.
- Exact catalog-number search filtering, so a query such as `SSIS-001` does
  not return an entire JavDB series.
- Actor search/detail and Person images.
- Category-aware provider routing for Jellyfin libraries.
- Request-scoped provider cookies through the
  `X-MetaX-Provider-Cookies` header.
- Provider catalog and settings page loaded from the backend.
- Signed same-origin image proxy for browser-visible search thumbnails and
  Jellyfin Person images, so actor/image downloads can carry provider cookies
  without exposing them in URLs and HTTP backends work behind HTTPS Jellyfin.
- Redirect hardening: credentials are removed when a redirect leaves the
  configured MetaX origin.
- Provider alias handling for `DMM → FANZA`, `MGStage → MGS`, and
  `ThePornDB → ThePornDBMovie` / `ThePornDBScene`.

## Requirements

- Jellyfin `12.x`.
- A reachable metaX backend exposing the MetaTube-compatible API and
  `/v1/metax/status`.
- HTTPS between Jellyfin and the backend whenever provider cookies are used.
- .NET SDK `10.0` only if you build the plugin from source.

The metaX backend has no authentication and the plugin has no token setting.
Keep the backend reachable from Jellyfin; no additional credentials are needed.

## Installation

### Option 1: Jellyfin plugin repository (recommended)

In Jellyfin:

```text
Dashboard → Plugins → Repositories → New Repository
```

Use:

```text
Name: metaX
URL:  https://github.com/strange-dragon/metaX-jellyfin/releases/latest/download/manifest.json
```

Then open **Catalog → Metadata → MetaX** and install the plugin.

The repository manifest is generated on publication by
[`.github/workflows/release.yml`](.github/workflows/release.yml). It points at
the matching plugin zip in GitHub Releases and includes its MD5 checksum.

### Option 2: Build from source and install manually

Build the plugin, then copy the generated files into Jellyfin's plugins
directory.

```bash
git clone https://github.com/strange-dragon/metaX-jellyfin.git
cd metaX-jellyfin

dotnet restore metaX-jellyfin.sln
dotnet test metaX-jellyfin.sln -c Debug
dotnet build Jellyfin.Plugin.MetaX/Jellyfin.Plugin.MetaX.csproj -c Release
```

The Release build produces:

```text
Jellyfin.Plugin.MetaX/bin/Jellyfin.MetaX@v0.2.0.3.zip
```

The archive contains `MetaX.dll` and `meta.json`. Stop Jellyfin, create a
versioned plugin directory, and copy both files into it. The plugin directory
name can vary, but a versioned name makes upgrades and rollbacks easier.

Common default locations:

| Installation | Plugin directory |
| --- | --- |
| Linux package | `/var/lib/jellyfin/plugins/MetaX_0.2.0.3/` |
| Windows | `%ProgramData%\Jellyfin\Server\plugins\MetaX_0.2.0.3\` |
| Docker | `/config/plugins/MetaX_0.2.0.3/` |

Example for a Linux package installation:

```bash
sudo mkdir -p /var/lib/jellyfin/plugins/MetaX_0.2.0.3
sudo unzip -o Jellyfin.Plugin.MetaX/bin/Jellyfin.MetaX@v0.2.0.3.zip \
  -d /var/lib/jellyfin/plugins/MetaX_0.2.0.3
sudo chown -R jellyfin:jellyfin /var/lib/jellyfin/plugins/MetaX_0.2.0.3
sudo systemctl restart jellyfin
```

If your Jellyfin service uses a different user or data directory, adjust the
paths and ownership accordingly. The plugin is loaded after Jellyfin restarts.

### Option 3: Dockerized Jellyfin

The plugin itself is not a separate service and does not have its own Docker
image. It runs inside the Jellyfin container. Mount or copy the plugin files
into Jellyfin's `/config/plugins` directory.

With a host directory mounted at `/config/plugins`:

```bash
mkdir -p ./jellyfin/config/plugins/MetaX_0.2.0.3

cp Jellyfin.Plugin.MetaX/bin/Release/net10.0/MetaX.dll \
  ./jellyfin/config/plugins/MetaX_0.2.0.3/
cp Jellyfin.Plugin.MetaX/meta.json \
  ./jellyfin/config/plugins/MetaX_0.2.0.3/

docker compose restart jellyfin
```

If Jellyfin is not managed by Compose, restart its container with
`docker restart <jellyfin-container>` instead.

If the backend runs in another container on the same Docker network, set the
plugin **Server** URL to the backend service name, for example:

```text
http://metax:18080
```

If the backend is on the host, use the host address and port instead. In both
cases, prefer an HTTPS reverse proxy for production. Backend deployment
instructions are in the
[metaX Docker documentation](https://github.com/strange-dragon/metaX/blob/main/docs/DOCKER.md).

## Configuration

Open **Dashboard → Plugins → MetaX** after Jellyfin has loaded the plugin.

### Server

- **Server**: full base URL of the metaX backend, such as
  `https://metax.example.com` or `http://127.0.0.1:18080`.

The settings page intentionally exposes only the server URL, library categories,
and provider cookies. Image quality, cropping, templates, translation, badge,
trailer, and substitution options use safe built-in defaults.

Use the backend's `/v1/metax/status` endpoint to verify connectivity:

```bash
curl http://127.0.0.1:18080/v1/metax/status
```

### Provider cookies

Provider cookies are configured per provider. A configured value is sent as
that provider's `Cookie` header. Leave a provider blank to disable its cookie
entry.

The settings page loads the provider catalog from the backend. Provider names
are normalized through the following aliases. ThePornDB API tokens use the
same cookie field as `access_token=YOUR_TOKEN`; set it for the movie, scene,
and actor provider rows:

- `DMM` → `FANZA`
- `MGStage` → `MGS`
- `ThePornDB` → `ThePornDBMovie` / `ThePornDBScene`

The backend receives the selected cookies in one request header:

```http
X-MetaX-Provider-Cookies: {"JavDB":"session=...; cf_clearance=..."}
```

The header is sent only to the configured MetaX origin. It is not sent to
arbitrary image hosts, and it is removed when a redirect leaves that origin.

### Library categories

Map each Jellyfin library to one of the metaX categories:

- `censored`
- `uncensored`
- `chinese`
- `amateur`
- `western`
- `hentai`

`fc2` is accepted as an alias for `uncensored`; `animation` is accepted as an
alias for `hentai`. Libraries without a mapping do not receive
category-scoped provider cookies.

For movie search, movie detail, and movie image requests, the plugin:

1. resolves the library category;
2. reads the category-to-provider mapping from `/v1/metax/status`;
3. sends only the cookies for providers in that category;
4. passes the category to the backend;
5. filters catalog-number search results to the exact number and removes
   duplicate rows within the same provider while keeping provider alternatives.

### Enable the metadata provider

In each Jellyfin library:

1. enable **MetaX** under metadata downloaders;
2. enable the desired MetaX image fetchers;
3. save the library settings;
4. run **Scan library** or **Refresh metadata**.

Use a **Movies** or **Mixed content** library for ordinary movie items. A
**Shows** library is also supported: MetaX appears as a series metadata
provider, and each title folder is mapped to one metaX movie record. For best
results, name the folder with the catalog number, for example `SSIS-001`.
Episodes inherit the series artwork; the backend is movie-oriented, so one
MetaX record is used per series folder.

## Security

- Provider cookies are credentials. Do not put them in URLs, screenshots, issue
  reports, or repository files. The metaX backend itself has no authentication,
  and the plugin does not provide or require a token.
- The plugin stores provider cookies in Jellyfin's plugin XML configuration in
  plaintext. Protect the Jellyfin configuration directory with filesystem
  permissions.
- Use HTTPS between Jellyfin and the backend; metadata and provider cookies are
  not encrypted otherwise.
- Provider cookie headers are limited to 16 KiB. CR/LF characters are rejected.
- Cross-origin redirects strip provider cookies and any authorization header.
- The signed Person-image proxy is anonymous because Jellyfin's image downloader
  has no user context; the signature prevents it from becoming an open proxy.

## Troubleshooting

### The provider catalog does not load

Check that Jellyfin can reach the backend:

```bash
curl -i http://backend-host:18080/v1/providers
curl -i http://backend-host:18080/v1/metax/status
```

Then verify the **Server** URL in the plugin settings. If the catalog cannot be
fetched, configured provider names are still shown and you can add a provider
manually with **Add provider**.

### Search returns a long list of unrelated JavDB titles

The plugin keeps only exact catalog-number matches when the query looks like a
catalog number. If the backend is old, update it to a build that includes the
JavDB exact-search filter; otherwise the plugin still filters the returned list
client-side.

### Metadata works but images do not

- Confirm the backend image routes are reachable from Jellyfin. Search
  thumbnails are proxied through Jellyfin, so they require the plugin image
  endpoint rather than direct browser access to an HTTP backend.
- If Person images fail, verify that Jellyfin's local HTTP API is reachable from
  the Jellyfin process.
- Check the Jellyfin log for `MetaX` image-proxy errors.
- Do not configure external image hosts as the backend URL.
- For a **Shows** library, confirm MetaX is enabled as both a series metadata
  provider and an image provider. The image provider supports `Series` items.

### Provider cookies are not applied

- Confirm the provider is present in the backend route for the library category.
- Confirm the library is mapped to the correct category.
- Check the backend startup log for unavailable providers or route gaps.
- A provider may still reject the request because of region, login, or anti-bot
  controls; see the backend provider documentation.

## Publish a plugin version

1. Commit the same four-part version in `Jellyfin.Plugin.MetaX.csproj` and `Jellyfin.Plugin.MetaX/meta.json` to `main`.
2. In GitHub open **Actions → Release plugin → Run workflow**, select **main**, enter the version without `v` (for example `0.2.0.3`), and run it. Use a repository account with write access; no personal token or terminal is needed.
3. The workflow checks the version, builds the ZIP, runs the tests, then creates the tag on the tested commit and publishes the ZIP and `manifest.json` in one release. It refuses to move existing tags or publish a stale manual run. The Jellyfin catalog URL stays unchanged.

Pushing a matching `v*` tag is still supported. Do not create a Release first. If publication is interrupted after creating a tag, inspect the existing tag, release and run before recovery; do not delete or force-move a tag to retry.

## Build and test

```bash
dotnet restore metaX-jellyfin.sln
dotnet test metaX-jellyfin.sln -c Debug
dotnet format metaX-jellyfin.sln --verify-no-changes --no-restore
dotnet build Jellyfin.Plugin.MetaX/Jellyfin.Plugin.MetaX.csproj -c Release
```

The test suite uses mocked HTTP responses and does not require a live metaX
server. It covers category filtering, provider aliases, cookie-header limits,
configuration normalization, image requests, signed image-proxy tokens, exact
catalog-number filtering, and redirect credential scoping.

## Attribution and license

This project is MIT-licensed. It is derived from the MIT-licensed
[metatube-community/jellyfin-plugin-metatube](https://github.com/metatube-community/jellyfin-plugin-metatube)
plugin. See [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md) for attribution.

The metaX backend remains in the separate
[metaX repository](https://github.com/strange-dragon/metaX). Amane GPL-3.0
source and fixtures are not copied into this repository.
