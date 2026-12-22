# Researching a mod at its source

What each source answers keylessly. How `mod fetch` downloads, and why, is in
`/home/hefker/nixos/docs/research/mod-sources.md`.

## Nexus Mods

Web pages and their tabs 403 to scripted fetches; the v2 GraphQL API answers without a key.
Send `-H 'Application-Name: mod' -H 'content-type: application/json'` to
`https://api.nexusmods.com/v2/graphql`, the query as `{"query": …}` (build it with
`jq -nc --arg q "$q" '{query:$q}'`):

- Game id from the URL's domain: `{ game(domainName:"cyberpunk2077"){ id } }`.
- Search, most endorsed first:
  `{ mods(filter:{gameDomainName:{value:"<domain>"}, name:{value:"<words>", op:WILDCARD}}, sort:{endorsements:{direction:DESC}}, count:10){ nodes{ modId name version endorsements updatedAt } } }`.
- A mod: `{ mod(modId:"<m>", gameId:"<g>"){ name version summary description status updatedAt modRequirements{ nexusRequirements{ nodes{ modId modName notes } } } } }`.
  `description` is BBCode, and usually where the supported patch and the off-site
  requirements (RED4ext, CET, a GitHub-only library) are written; `nexusRequirements` lists
  only the Nexus ones the author ticked.
- Its files: `{ modFiles(modId:"<m>", gameId:"<g>"){ fileId name version category date } }`.
  The file to fetch is the newest `MAIN`; `OLD_VERSION`, `ARCHIVED` and `REMOVED` are history.

Fetch with `mod fetch nexus:<domain>/<modId>/<fileId>`. Without Premium it is refused: give
the user the files-tab URL (`https://www.nexusmods.com/<domain>/mods/<m>?tab=files`) and ask
for the `nxm://` link from the file's Mod Manager Download button, which `mod fetch` takes as
its source, or for a hand download's path, fetched as `mod fetch <path> --from <files-tab URL>`.

## GitHub

`gh release list --repo <o>/<r>` and `gh release view <tag> --repo <o>/<r>` give versions,
assets and notes; the README states requirements and supported patches.
`gh search issues --repo <o>/<r> "<patch>"` and the open issues sorted by newest find breakage
since the pinned patch. Fetch the release asset's `github.com/…/releases/download/…` URL,
never a `/releases/latest/` one.

## Thunderstore

`https://thunderstore.io/api/experimental/package/<namespace>/<name>/` gives `latest`
(`version_number`, `dependencies` as `namespace-name-version`, `date_created`) and
`is_deprecated`. Fetch the versioned `https://thunderstore.io/package/download/<ns>/<name>/<version>/`.

## Steam Workshop

`curl -s https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/ -d itemcount=1 -d 'publishedfileids[0]=<id>'`
gives title, description and `time_updated`. Fetch with `mod fetch workshop:<id>`. For a game
anonymous steamcmd can't reach (Palworld), it has the running Steam client subscribe the
user's account to the item and download it, so Steam must be open and signed in; fetch only
items the user has agreed to add. It never subscribes to an item's dependencies: it prints
those a Palworld package's `Info.json` lists, which can miss some, so read the page's required
items too, and map each to a list key (`UE4SSExperimentalPW` is `ue4ss`) or a new entry.

## Everything else

Web search (Reddit, the game's modding wiki or Discord-mirrored FAQs) is corroboration:
tag what it alone supports **unverified**, with its link.
