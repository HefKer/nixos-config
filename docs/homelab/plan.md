# Homelab build plan

**What this is.** The decisions of the homelab map (HefKer/nixos-issues#88) in one place, then the
build as ordered phases of about one weekend each. Every phase ends with a "done when" line and leaves
the system working. Nothing below is left to decide unless it sits under
[Left to judgement during the build](#left-to-judgement-during-the-build).

**How to read it.** Each pick names the concept behind it and the alternative it beat, so a settled
choice is not argued again. Detail lives in the research files under [`docs/research/`](../research/)
(gitignored, present only in the main checkout) and in the tickets, cited as `#N` in
`HefKer/nixos-issues`. This file is the index.

**State on 2026-12-10: nothing is built.** No hub is installed, no pool exists, no account is opened,
no certificate is issued. Every command in the research files comes from documentation and is
unexecuted. Wattages are estimates until measured at the wall. Prices are dated where given.

**Standing rules** (from the map):

- Ship the well-trodden option; name the hard way and leave it for later.
- Nothing is reachable from the internet. One exception: Minecraft, through a relay.
- Services may break; the household's internet may not. Anything on that path gets a fallback first.
- Pay only for dumb encrypted storage.
- Nothing irreplaceable leaves its current home until a restore from the new one has been proven.

---

## 1. Hardware roles

| Machine | Role | Where | Idle draw (estimate) | Per year at 16.7¢/kWh |
|---|---|---|---|---|
| i7-9700K tower (PRIME Z390-A, 32 GB, six SATA ports, RTX 2070 Super, 750 W supply) | **Hub**, host `hub`: all storage and every service | The user's room first; the workshop desk after the cable run | 45–65 W with the card in | $66–95 |
| Latitude 5550 (16 GB DDR5) | **Agentspace**: agents at full load, in agent boxes | Indoors, on its own battery | about 26 W | about $38 |
| Raspberry Pi 4 (one of three) | Second DNS resolver, nothing else | Beside the router | 3–5 W | $4–7 |
| Latitude 5440 | Cold spare for the hub; install practice target | Shelf | 0 | 0 |
| Netgear GS324 (unmanaged, 24 ports) | Switch at the hub's end of the cable | With the hub | at most about 11 W | at most $16 |
| GL-MT6000 router, AT&T gateway in IP Passthrough | Kept as they are; no router is bought | Router room | already running | none added |
| WD20EARS 2 TB disk | Second local backup copy, once emptied | Inside the hub, on SATA, ext4 | in the hub's figure | none added |
| TeamGroup Vulcan Z 1 TB SATA SSD | Hub system disk, unmirrored | Inside the hub | in the hub's figure | none added |
| Kioxia 512 GB 2230 NVMe | Held for the 5550's second slot | Drawer | 0 | 0 |

**Deliberately unused by this plan:**

- Two Raspberry Pi 4s: spares. One could become an off-site backup target later (a hard way, §8).
- Latitude 5430: parked by the map (#228). Briefly the flake host `lat5430` (#338), it now runs
  Windows for a family member and is out of the flake; the plan gives it no homelab job.
- Ryzen 5 5600X parts, four Latitude E7470s: no role. Selling is the owner's call, tracked outside the
  map (#363). The plan assumes $0 in proceeds.
- The i7-4790K set and the 1200 W supply: given away.

**Why the tower and not a laptop** (#91). The concept: a hub is judged by memory, disk bays and idle
power, not speed. The tower already has 32 GB and takes the data disks inside on SATA. A Latitude would
need about $175–490 of RAM and a USB enclosure, and a mirror behind one USB bridge is a single point of
failure that OpenZFS itself calls unreliable (#92). The tower's cost is more idle power and no battery.

**Why the agentspace is its own host** (#179, ADR 0014). Agents pin the CPU and break configurations;
the hub holds photos and backups. The two never share a machine.

**When the hub is outgrown.** Any one of: memory above about 28 GB in normal use; Minecraft lagging
while other services are busy; no free bay for the next disk. A migration moves the disks to another
machine. Until then nothing is bought to replace it.

**Not met: the "build box" requirement.** The assembly ticket (#101) asks for one strong host as
remote Nix builder, agent host and Incus remote, at twice the i7-9700K's multicore speed with 64 GB.
Nothing on hand meets that, and no ticket funded it. The agentspace covers the agent-host part at
16 GB. The remote builder and Incus remote are in no phase and block nothing: they are deferred to
#416, set up only if building on the desktop becomes a problem.

Sources: [inventory and hardware claims](../research/homelab-hardware-claims.md),
[cost comparison](../research/homelab-cost-comparison.md), [hub resale](../research/hub-box-resale.md),
[garage viability](../research/homelab-garage-viability.md), [router](../research/homelab-router.md).

### Siting (#90, #370)

- Indoors only. The garage breaks the 35 °C limit of this hardware most summer afternoons.
- The hub goes in the workshop, at the old desk: open air, off the floor, never in a closet. Fallback:
  the user's room.
- The hub is **built in the user's room**, on the wired line already there, with the switch splitting
  it. It moves once the attic cable exists. The plan does not wait on the cable.
- The cable is pulled through the attic **before April**: a Houston attic is unsafe from late spring.
  Two solid-copper Cat6 cables in one pull if a cable is bought (cap $80). A cable already on hand is
  used if it is solid-copper Cat5e or better and long enough.

### Money

| Line | Cap | Bought when |
|---|---|---|
| Two 8 TB CMR disks, refurbished enterprise, ≥ 2-year seller warranty, ≤ $25/TB | $400 | Before phase 2 |
| Metering plug (Kill A Watt P4400) | $30 | Before phase 1 |
| Hub UPS, line-interactive pure sine, ≥ 1000 VA | $190 | Phase 12, if at all |
| Router-room UPS, 600 VA standby | $90 | Phase 12, if at all |
| Cat6 and wall plates | $80 | Phase 11 |
| ONT 12 V mini-UPS | $40 | Phase 12, if at all |
| Scanner (Brother ADS-1800W), outside the cap | $295 | Phase 9 |

The one-time cap is **$800**, the user's money alone (#214). The first five lines total $790 before
tax, which passes $800 with tax; the cable line was added after the cap was checked (#370). The user
accepted this on 2026-12-10: the lines are bought over time, not at once.

Monthly: Backblaze B2 about $12.51 at 1.8 TB, inside the $30/month rent cap. Yearly: Bitwarden Premium
$19.80. The domain is already owned.

---

## 2. Storage

Detail and the exact commands: [homelab-storage.md](../research/homelab-storage.md) (#92).

**The concept.** Two different failures need two different tools. A dead disk is survived by
**redundancy** (a mirror). A bad `rm -rf`, or an app corrupting its own data, is survived by
**history** (snapshots), because a mirror copies the mistake to both disks at once. Neither is a
backup: both live in one machine in one house.

**Filesystem: ZFS for data, ext4 for the system.**

- ZFS is the only candidate with checksums on every block, repair from the other half of the mirror,
  cheap snapshots per dataset, and one instant covering many datasets.
- It beat mdraid + ext4 (cannot detect or repair silent corruption) and btrfs RAID1 (the real
  alternative, and the fallback if ZFS's kernel coupling wears thin).
- Its cost: ZFS is built outside the kernel tree, so the hub stays on the default LTS kernel and must
  never take the laptop platform's `linuxPackages_latest`. A kernel ZFS does not support fails
  `nix flake check`, not a boot.
- Non-ECC memory is accepted; memtest runs before the pool is created.

**Disks.**

- System: the 1 TB SATA SSD, alone. It holds `/`, `/nix`, caches and ntfy. A dead SSD is a reinstall
  from the flake plus the pool key, not data loss. The hub boots and takes SSH with the pool missing.
- Data: one mirror of two 8 TB disks. About 7.3 TiB usable; the 3.2 TB planning total sits under half.
- Growth, at 70% used: a second mirror pair in the last two SATA ports, or two larger disks.
- The pool is encrypted (`encryption=on`, key file on the SSD, copy in escrow). Reason: refurbished
  disks go back under warranty with data on them, and encryption cannot be added later.

**Datasets.** Pool `tank`; `compression=lz4`, `atime=off`, `xattr=sa`, `ashift=12`.

| Dataset | Mounted at | Holds | Snapshots kept (hourly / daily / monthly) |
|---|---|---|---|
| `tank/data/documents` | `/srv/documents` | Paperless originals and archive | 48 / 90 / 36 |
| `tank/data/photos` | `/srv/photos` | Immich originals | 48 / 30 / 12 |
| `tank/data/photos/{thumbs,encoded-video}` | under `/srv/photos` | Re-derivable files | none |
| `tank/data/files/sync` | `/srv/files/sync` | The Syncthing folders | 48 / 30 / 12 |
| `tank/data/files/bulk` | `/srv/files/bulk` | The bulk store | 48 / 30 / 12 |
| `tank/state/<service>` | `/var/lib/<service>` | Each service's state | 48 / 30 / 3 |
| `tank/db/postgresql` | `/var/lib/postgresql` | The shared database | 48 / 30 / 3 |
| `tank/media` | `/srv/media` | Movies, shows, music | 7 daily |
| `tank/backup` | `/var/backup` | Database dumps | 7 daily |
| `tank/scratch` | `/srv/scratch` | Imports, unfinished downloads (quota) | none |

- Snapshots are taken by **sanoid**. The built-in `autoSnapshot` has one retention for the whole
  system, so it cannot keep documents longer than media.
- Before any upgrade: `zfs snapshot -r tank@pre-<date>-<what>`. One recursive snapshot catches state,
  database and data at the same instant.
- Scrub monthly. Pool events reach the phone through ZED's built-in ntfy settings.
- ARC (ZFS's cache) is capped at 8 GiB, so Minecraft's 10 GB still fits.

**Undo, in four procedures** (storage findings, section 7): copy a file back from
`.zfs/snapshot`; roll one app back with its one database restored from a dump; clone a snapshot and
look before any `zfs rollback -r`; replace a dead disk by serial number. **None has been run.** Phase 2
rehearses them on a scratch dataset and corrects the text.

---

## 3. Backup

Detail and the exact commands: [homelab-backup.md](../research/homelab-backup.md) (#93).

**The concept: 3-2-1.** Three copies, on two kinds of storage, one of them elsewhere. And a backup
that has never been restored is a hope, so the design includes how restores are proven.

**Tool: restic**, through `services.restic.backups`. It encrypts on the hub and writes to any dumb
blob store. borg and `zfs send` both need a smart server on the far side, which is the lock-in this
effort avoids. kopia has no NixOS module.

**The three copies.**

1. The ZFS mirror with its snapshots.
2. A restic repository on the old 2 TB disk, inside the hub, on **ext4**, so a ZFS bug cannot reach it.
3. A restic repository at **Backblaze B2**, in a US region away from the Gulf.

**Tiers.**

| Tier | What | Copy 2 (local) | Copy 3 (B2) |
|---|---|---|---|
| T1 critical | Documents and the paperless export, database dumps, service state, `/var/lib/nixos`, the Minecraft world, the notes vault, the Bitwarden export | always | 30 daily, 12 weekly, 36 monthly, 10 yearly |
| T2 irreplaceable bulk | Photo originals, the synced folders | while it fits in about 1.6 TB | 14 daily, 8 weekly, 24 monthly |
| T3 re-obtainable | Media, old games, the osu backup, scratch | no | no |
| Local-only for now | The bulk store, until the clean-out (#361) says what in it is irreplaceable | no | no |

Caches, thumbnails and live database files are never backed up. The database is backed up as
per-database dumps, which are also the per-app undo.

**A compromised hub cannot delete off-site history.** The hub's B2 key has no delete permission.
restic then falls back to *hiding* files, and a bucket rule the hub cannot edit purges hidden files
after 30 days. An attacker on the hub can hide history for 30 days, not destroy it. This rests on
restic's source and B2's capability page and is untested.

**Cost.** $6.95/TB/month: $12.51 at 1.8 TB, $24.33 at 3.5 TB. A full restore is free (egress up to
three times what is stored). If the off-site set passes about 2.5 TB, move to Hetzner BX21. The data
clean-out happens **before** the first T2 upload, or deleted data is paid for under retention. At the
planned 200 Mbit/s upload, 1.8 TB takes about 20 hours.

**Each job takes its own snapshot**, `tank@restic-<job>`, reads through its fixed path and destroys
it. Sanoid's names change hourly, which would make restic re-read every file.

**Schedule.** 01:15 database dumps; 01:30 paperless export; 02:00 T1; 02:30 T2; 04:30 local copy;
Sunday prune; Wednesday checks.

**Secrets and escrow.**

- Rotatable secrets (the B2 key, ping URLs) go in sops.
- The restic passwords and the pool key cannot be rotated, so by ADR 0006 they are **not** in sops:
  root-only files on the SSD, placed by hand.
- Escrow is two places: the password manager, and **one paper sheet kept outside the house** with
  both restic passwords, the pool key, the B2 login with its recovery codes, Bitwarden's recovery
  code and the Bitwarden export's password.
- Restore from nothing: the master password from memory, then the password manager or the sheet, then
  any Linux machine with `nix shell nixpkgs#restic`.

**Proving restores.**

- Weekly, automated: read 5% of the B2 repository; read all of the local one (which also tests the
  old disk); restore a canary file and compare its hash.
- Quarterly: restore a photo folder and one database dump into scratch.
- Yearly, "the house is gone": on a machine that is not the hub, from the escrowed secrets only.

**Workstations and the phone** are not backed up separately. The hub holds their Syncthing folders
and the phone's photos, and those ride T2.

---

## 4. Network

### Access to hosts (#202, #178)

- **LAN SSH with keys is the path that must always work.** One key per admin device, listed once.
  Passwords off, root login off. It depends on nothing but the host and the switch.
- The user has a password on headless hosts (hash in sops). sudo asks for it, and it makes a keyboard
  and monitor a working rescue. Passwordless sudo was rejected.
- Workstations are unchanged.
- Installs: x86 by nixos-anywhere and disko from a custom installer USB; the Pi by an SD image of its
  own configuration, built on the desktop under emulation. Each host's SSH key is generated first and
  added to sops, so secrets decrypt on first boot.
  [Procedures](../research/homelab-headless-install.md).

### Names and HTTPS (#350, ADR 0015)

- Every service and machine is `<name>.home.hefker.dev`. `home.arpa` is dropped.
- **HTTPS from the first service.** `.dev` is on browsers' HSTS preload list, so plain HTTP is refused.
- One wildcard certificate, `*.home.hefker.dev`, from Let's Encrypt by DNS-01. The concept: the
  certificate authority checks control of the name through a DNS record, so nothing has to be reachable
  from the internet.
- The challenge is **delegated**: one CNAME points `_acme-challenge.home` at a throwaway deSEC zone,
  and the hub's token can write only that record. A compromised hub cannot touch the domain.
- The names resolve only inside: from the Pi-holes at home, through Tailscale split DNS away. A
  device using its own encrypted DNS must turn it off at home.
- An expired certificate is a hard outage with no click-through. It is covered by a certificate-age
  alert and nothing else.

### Services on the hub (#96)

- **Native NixOS modules by default**; a container only when nixpkgs has no usable module. Versions
  then live in `flake.lock`.
- `custom.services.<name>.enable` in a flat `modules/services/`, switched on only in the host file.
- One nginx on the hub serves every name over TLS. Services bind to loopback; only the proxy and ntfy
  open the firewall.
- One shared PostgreSQL, a database per service, reached over the unix socket with no password.
- State in five classes with fixed paths: state, database, data, media, cache (§2's table).
- **Upgrade rule:** apps migrate their database on start, so a generation rollback alone leaves an old
  program on a new database. A version change is preceded by the recursive snapshot; undo is the
  generation and the data together.

[Findings](../research/homelab-service-delivery.md).

### DNS (#94)

**The concept.** A network-wide resolver blocks ads for every device and gives services names. It
also sits on the path of every page load, so it is the one service that can take the household
offline.

- **Pi-hole**, configured only from Nix, on two machines: the hub and the Pi.
- **Both are handed out by the router's DHCP, and both block.** Clients do not treat a second DNS
  server as a standby; they use either. A second server that did not block would leak ads at random.
- Same module on both, so Nix keeps them identical. The risk they share is a bad change, so the hub
  gets a DNS change first and the Pi the next day, never both in one command.
- One wildcard line sends every `home.hefker.dev` name to the hub; machines get explicit records. The
  Pi-holes answer that zone themselves and never forward it.
- Addressing: DHCP reservations on the router, with the hub's and Pi's addresses also kept once in
  `consts`.
- Beat: blocky (no interface for the household), AdGuard Home (settings change from its web page),
  unbound alone (no block lists).
- **The fallback of last resort** is a card left by the router: blank both DNS fields and reconnect.
  It is rehearsed once on purpose.

[Findings](../research/homelab-dns.md) (written before the domain changed; read `home.arpa` there as
`home.hefker.dev`).

### Remote access (#95)

- **Hosted Tailscale**, already on the desktop, lenovo and phone. No port is forwarded. Its cost:
  membership and policy live at Tailscale. Plain WireGuard is the hard way.
- The hub joins **tagged** (`tag:server`, no key expiry), by one command typed over LAN SSH. No auth
  key is stored.
- The hub advertises only **its own LAN address as a /32**. A service name then resolves to the same
  address at home and away, and no laptop at home routes LAN traffic through the hub.
- Policy: the user's devices reach servers; servers reach only servers, so a compromised hub cannot
  dial the phone or laptop.
- Split DNS for `home.hefker.dev` points at the hub's resolver. "Override DNS servers" stays off.
- Tailscale SSH stays on hub, desktop and lenovo only (the free plan lists five hosts). The agentspace
  and the Pi use plain key SSH.
- Household devices do not join. They use the LAN.

[Findings](../research/homelab-remote-access.md).

### Alerts (#128)

**ntfy** on the hub, reached by the phone over Tailscale with instant delivery. Publishers use `curl`
with one token each. [Findings](../research/homelab-push-notifications.md).

---

## 5. One tool per goal

| Goal | Tool | Why it beat the alternatives | Ticket and findings |
|---|---|---|---|
| Photos | **Immich** | The only candidate with its own background-upload apps on Android and iOS and a free account per person. PhotoPrism has no app of its own; Ente needs an S3 store and five subdomains. | #97, [photos](../research/homelab-photos.md) |
| Video | **Jellyfin** | No account and no paid tier; Plex and Emby charge for hardware transcoding. | #98, [media](../research/homelab-media.md) |
| Music | **Navidrome** | Light, and keeps the Spotify-for-discovery, owned-albums-at-home shape already chosen. | #98 |
| Files | **Syncthing + a bulk store over SSHFS** | The sync is already built for 11 folders; the bulk store needs nothing on the hub but sshd. Nextcloud, SMB and NFS add a server nobody asked for. | #99 |
| Documents | **paperless-ngx** | OCR, search and learned classification in one native module. Docspell and Mayan are not in nixpkgs. | #100, [documents](../research/homelab-documents.md) |
| Passwords | **Hosted Bitwarden (kept)** | The vault is encrypted on the client, so it is dumb encrypted storage. It must stay reachable with the hub gone, because the backup's escrow lives in it. | #201, [passwords](../research/homelab-passwords-https.md) |
| Notes | **Obsidian + Syncthing (kept)** | Nothing is paid for; the hub only becomes an always-on peer. | #201 |
| Smart home | **Home Assistant**, native | Runs beside everything else; the first phase needs no hardware. | #205 |
| Game server | **Modded Minecraft**, sandboxed unit, relay | Friends join without a VPN and the home address is never shown. | #182 |
| Battery | **NUT** with two UPS units | Buys a clean shutdown and an alert. Waits on #415. | #203, [UPS](../research/homelab-ups.md) |

The settings that matter per tool:

- **Immich.** Manages its own library under `/srv/photos` in plain date folders, storage template on
  before the first upload. Machine learning on the CPU at low priority. A major version lands about
  every five months and downgrades are unsupported, so an Immich version change follows its written
  upgrade steps (#97, item 8): phones first, snapshot, rebuild.
- **Jellyfin.** Transcodes on the Intel integrated graphics through VA-API, not QSV (its runtime for
  this generation is deprecated and marked insecure) and not the NVIDIA card. The concept: *direct
  play* sends the file as it is; *transcoding* re-encodes it live for a client that cannot play it.
  Screens: two Samsung TVs (Tizen), an LG (webOS) and an Apple TV 4K, all with Jellyfin apps.
- **Navidrome.** Reads `/srv/media/music` read-only and groups by tags, so tagging is the real work.
- **Files.** The hub joins all 11 folders send-receive, with no Syncthing versioning (snapshots are
  its undo). `~/hub` mounts on first access and a down hub is an error there, never a hung boot. Files
  are the user's only.
- **Paperless.** A Brother ADS-1800W pushes scans by SFTP to a chrooted, key-only `scanner` account
  whose one folder is the consume directory. No driver. Rules classify from day one; learned
  classification after about 100–200 filed documents.
- **Home Assistant.** Presence and storm alerts first. Cameras stay on their own recorder and are only
  shown. The lock may be watched and locked, never unlocked automatically, and is best-effort.
- **Minecraft.** 10 GB reserved, its own user, no view of `/srv`, allowlist on. Sleeps when empty.
  Route: playit.gg free, then its paid tier, then an own VPS relay. Never a port forward.
- **The RTX 2070 Super** stays in the hub to serve the small utility model to the desktop and lenovo
  (#91, amended 2026-12-06).

---

## 6. The phases

Order rules: storage and backup come before anything irreplaceable; names, certificate and DNS come
before the first app, because apps store their own address; DNS gets its second resolver before the
household uses it; the password and notes tier lands last.

**Before phase 1** (errands, no weekend):

- Buy the metering plug and the disk pair. Confirm CMR on each model's datasheet.
- Read SMART on the system SSD. Add a passphrase to each admin SSH key (`ssh-keygen -p`).
- Run memtest on the hub.
- BIOS on the hub: *Restore AC Power Loss = Power On*; integrated graphics kept on with the card
  fitted ("iGPU Multi-Monitor").

### Phase 1: the hub exists

- Flake groundwork, once: `modules/services/`, a headless-host option (LAN SSH, keys, sops password),
  hosts setting their own `nixpkgs.hostPlatform`, core slimmed for servers, the `disko` input, the
  installer ISO. Record `custom.services` in an ADR and **Service** in `GLOSSARY.md`.
- Install `hub` by nixos-anywhere onto the SSD, in the user's room. Set `networking.hostId`.
- Join the tailnet tagged. Bring up ntfy and subscribe the phone.
- Measure the hub at the wall, idle and with the utility model loaded.

**Done when** a rebuild from the desktop with `--target-host` succeeds, a console login with the
password works, a test `curl` reaches the phone through ntfy, and the two wattages are written into
this file.

### Phase 2: the pool, and undoing mistakes

- Burn in both disks inside the return window.
- Create `tank` and the datasets of §2. Sanoid, monthly scrub, ZED alerts to ntfy, the ARC cap.
- Rehearse procedures (a), (c) and (d) on a scratch dataset, pulling one disk for (d).

**Done when** a deleted test file is recovered from a snapshot, the pool has resilvered after a
pulled disk, a ZED alert reached the phone, the hub boots with the pool disconnected, and the
storage findings' procedures are corrected to what actually happened.

### Phase 3: backup, proven before anything depends on it

- Copy `BACKUP_2TB` as it is into `/srv/files/bulk/inbox/` and verify by hash. Only then move that
  disk inside the hub, format it ext4, and make it copy 2.
- Open B2: bucket, no-delete key, the 30-day lifecycle rule, a spend cap. Test that the hub's key
  really cannot delete.
- restic jobs for T1 and T2, the dump timer, healthchecks.io pings, failure alerts.
- Write the escrow sheet; put it outside the house.
- Add the hub as a sops recipient before the B2 key is needed.

**Done when** a canary file is restored from B2 on a machine that is not the hub, using only the
escrowed secrets; a hidden file has been recovered with the master key; and a deliberately failed
job produced both an ntfy alert and a healthchecks.io email.

### Phase 4: names, certificate, and two resolvers

- Boot the Pi from its own SD image; give the Pi and the hub DHCP reservations.
- deSEC account and zone, the one CNAME in Cloudflare, the wildcard certificate, nginx with TLS, the
  certificate-age alert.
- Pi-hole on the hub, then on the Pi a day later. A weekly list refresh.
- Rollout steps 0–3 of the DNS findings: record what clients get today (IPv6 included), `dig` each
  resolver, then point **only the user's own devices** at both for a week, with a kill test on each.
- Check that neither the Pi-hole upstreams nor the router's rebinding protection breaks local answers
  for a public name.

**Done when** a test page at a `home.hefker.dev` name loads over HTTPS with no warning on the desktop
and the phone, and each resolver has been powered off in turn with the user's devices still browsing.

### Phase 5: DNS for the household, and reaching home from outside

- A week after phase 4: lower the router's lease time, set both DNS fields, then rehearse the rollback
  once on purpose. Leave the one-minute card by the router. A week later, power each resolver off in
  turn.
- Tailscale: approve the /32, write the policy (members to servers, servers to servers, phone SSH in
  `check` mode), split DNS, move `--ssh` out of `core`, remove the stale node.

**Done when** a household device blocks an ad domain with either resolver powered off, the rollback
has been done once and timed, and the phone on mobile data opens a service by its home name.

### Phase 6: files

- The hub joins all 11 Syncthing folders. `~/hub` by SSHFS on desktop and lenovo.
- The synced set joins T2; the notes vault and a first Bitwarden export join T1.

**Done when** a file saved on the lenovo with the desktop off appears on the desktop later; `~/hub`
mounts at home and over Tailscale; and the night's backup lists the synced folders.

### Phase 7: photos, first phone

- PostgreSQL and Immich; the nginx site with its large-upload settings; accounts and storage labels.
- The user's Android phone backs up.

**Done when** the phone shows nothing pending, a photo taken away from home arrives over Tailscale,
and the originals appear as dated files under `/srv/photos`.

### Phase 8: photo imports (one weekend per person, repeated)

- Google by Takeout and `immich-go`, **one Takeout series per run**. Local folders after separating
  personal video from media. Read each account's "Storage saver" setting when requesting the Takeout.
- Import one person first and read the job rate before planning the rest.

**Done when**, for that person, the hash check against the server shows zero unexplained misses.

### Phase 9: documents

- Buy the scanner after a listing pass. paperless, the `scanner` account, the scan profile.
- Run the yearly "house is gone" drill early, with paperless's sanity checker.

**Done when** a sheet fed to the scanner is searchable by its text within minutes, and the restore
drill has passed once. Only then is any paper shredded.

### Phase 10: household phones, and the 90-day clock

- The Immich app on each household phone; iPhones pull their originals down from iCloud. Nobody uses
  "Free Up Space" during the run.

**Done when** every phone shows nothing pending and the start date of the 90 days is written into §7.

### Phase 11: the hub moves to the workshop

- Pull the cable through the attic, before April. Move the hub, switch and (if bought) its UPS.

**Done when** the hub answers at the same name from the workshop and a file copy between desktop and
hub runs at gigabit speed.

### Phase 12: battery, once the home-energy question lands

- If no house battery comes (#415): buy the two UPS units and the ONT's mini-UPS; NUT on the hub with
  the five-minute shutdown; the Pi moves onto the router-room unit.
- If one comes: check its switchover time and whether it can signal the hub before dropping any unit.

**Done when** pulling the plug produces an on-battery alert, a clean shutdown after five minutes, and
a hub that boots by itself and announces it when power returns.

### Phase 13: media

- Jellyfin with VA-API, Navidrome, the `/srv/media` layout. The library is sized at first import.
- One household Fire TV Stick is on the second internet line and must join the home Wi-Fi to see the hub.

**Done when** a TV and the phone each play a film directly, and one forced transcode shows on the
integrated graphics in `intel_gpu_top`.

### Phase 14: Home Assistant

- Home Assistant and `matter-server`; the phone's presence over Tailscale; a storm-warning automation;
  the recorder's streams; the desk light bar by Matter.
- Block the recorder from the internet only after its owner has been asked about its two unexplained
  admin accounts.

**Done when** presence follows the phone and a storm warning for the area reaches it.

### Phase 15: Minecraft and the user's projects

- The sandboxed Minecraft unit with sleep-when-empty, the playit agent; SeatWatch and the bots as
  services with their own databases.

**Done when** a friend joins through the relay address with voice chat working, the server sleeps
when empty, and SeatWatch runs from its own database.

**Small later phases, any order:** the utility model served from the hub's card; Wake-on-LAN sent
from the hub; a Proton exit node through the hub; *arr automation after Jellyfin works (wanted,
#349).

---

## 7. Migration and cutover

The rule: nothing irreplaceable leaves its current home until a restore from the new one has been
proven.

| What | Leaves its old home when | Then |
|---|---|---|
| `BACKUP_2TB`'s 707 GB | The copy on the pool is hash-verified (phase 3) | The disk is reformatted as copy 2 |
| Google Photos, iCloud Photos | 90 days of running both, **and** all four: zero unexplained misses in every hash check; every phone at nothing pending for 30 days; one Immich upgrade survived; one off-site restore of originals plus the Immich database proven | Turn cloud backup off, pay one more billing cycle, delete the cloud copies. The Google family plan is its owner's to cancel. |
| Takeout archives | The same cutover | Deleted |
| Paper that the policy allows shredding | One off-site restore has passed on a machine that is not the hub | Shredded, cross-cut |
| The `Phone Images` synced folder | Reviewed when the 90 days end | Kept or dropped then |
| Bitwarden | Never | Kept; a quarterly export goes into T1 |
| Spotify, other media subscriptions | Not decided by this plan | See below |

No file cloud is paid for, so nothing is cancelled there. 90-day clock started: *not yet*.

---

## 8. The hard ways, named and skipped

Each is a deliberate deep-dive for later, not a phase.

- **NixOS as the household router.** It would put a hobby machine on the path of everyone's internet.
- **A self-hosted coordination server** (Headscale) or plain WireGuard. Headscale needs a public
  service at home; WireGuard needs a forwarded port and dynamic DNS.
- ***arr automation.** Six or more services and a VPN download path. A later phase the user wants.
- **Storage:** root on ZFS erased at every boot; the pool declared in disko; `zfs send` replication;
  btrfs RAID1.
- **Backup:** a Pi with a disk at someone's house as an append-only target; Object Lock; Shamir-split
  escrow; self-hosted healthchecks.
- **DNS:** unbound recursing from the root; one floating address with keepalived; intercepting
  port 53.
- **Certificates:** a private certificate authority with step-ca.
- **Passwords:** Vaultwarden. It fails the hub-gone test for the escrow.
- **Network:** a managed switch with VLANs; mainline OpenWrt on the router.
- **Files:** NFS, if browsing `~/hub` feels slow.
- **Pi:** the vendor kernel through nixos-raspberrypi.
- **Battery:** a power station or generator for hurricane outages, which no UPS covers.

---

## 9. Out of scope, and why

- **Anything reachable from the internet.** The audience is the household LAN and the user's own
  devices over VPN. An owned domain and public certificates for inside-only names are allowed (#350).
- **Family and friends reaching services from their own homes.** It needs an identity layer and
  hardening against strangers, roughly doubling the work. One exception: Minecraft through a relay.
- **NixOS as router or firewall.** It conflicts with the connectivity rule.
- **Organising the files themselves.** Its own effort (#361). This plan only provides the landing
  zone, `/srv/files/bulk/inbox`.
- **Selling unused hardware.** The owner's call (#363).
- **Hours of power in a hurricane.** A house battery or generator, weighed in #415.

---

## Left to judgement during the build

Not decided by the map; each is settled in the phase named, by measurement or by the user.

1. **Monitoring's shape** (phase 1 onward). ntfy is decided; what is not: whether `health` gets a
   server role on the hub, and where the check that notices *the hub itself* is down runs (the Pi is
   the candidate). Each phase adds its probes at the hook points its ticket names: pool events and
   capacity at 70%; backup failure, staleness and size jump; a resolver probe on each DNS machine;
   certificate age; Immich's integrity report and time since each phone's upload; paperless consume
   failures; UPS events.
2. **Battery** (phase 12) waits on the home-energy verdict (#415). Until then an outage is a hard
   power cut for the hub. ZFS and PostgreSQL survive that by design; the ext4 SSD and the Nix store
   may need `nix-store --verify --check-contents --repair`.
3. **The remote builder and Incus remote** asked for in #101: deferred to #416, picked up only if
   building on the desktop becomes a problem. Nothing in the phases depends on it.
4. **How the utility model is served from the hub**: which build (Vulkan or CUDA), and which clients
   point where.
5. **Whether 16 GB holds on the agentspace**, measured once agents run there. 32 GB of DDR5 was about
   $490.
6. **The second cable** in the attic pull, and whether a cable already on hand is good enough.
7. **Where the escrow sheet lives**: a bank box or a fire- and water-rated box. Nobody outside the
   Gulf Coast can hold it.
8. **The second internet line**: which devices move to the home Wi-Fi, and whether that line becomes
   the router's failover.
9. **Media**: where the library comes from and how big it is; any media subscription's fate.
10. **Whether the off-site set fits B2's price** after the clean-out, or moves to Hetzner past 2.5 TB.
11. **Keeping the configuration readable as it grows** (nix-topology, per-service notes). Judged once
    several services exist.
12. **Defaults the research took without the user**, each open to overturning on its ticket: pool
    encryption and the 8 TB size (#92); B2 over Hetzner, the old disk as copy 2 (#93); Pi-hole over
    blocky, no port-53 interception (#94); manual tailnet join, tailnet lock off (#95); CPU machine
    learning, the 90-day run (#97); Navidrome beside Jellyfin (#98); English-only OCR, SFTP for the
    scanner, the shred policy (#100); five minutes on battery (#203).

**Known unverified, to settle by doing:** the Pi booting on the mainline kernel; the no-delete key
ending in hides; `.zfs` paths under legacy mountpoints; the router's IPv6 DNS advertisement; Android
accepting the /32; the integrated graphics staying on beside the NVIDIA card; `immich-go` against the
current Immich; a free playit account carrying both tunnels; the UPS `offdelay` setting.
