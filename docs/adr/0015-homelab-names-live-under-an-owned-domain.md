# Homelab names live under home.hefker.dev

Status: accepted

The homelab is LAN-only, yet every service and machine is named
`<name>.home.hefker.dev`, under a public domain, and served over HTTPS from the
first phase. Apps and bookmarks store a service's name, so it is chosen once; a
public certificate authority only issues for a domain whose control can be
proved, and a certificate every device already trusts is the only way to get
HTTPS on phones, TVs and guests' devices with no per-device setup. The hub
proves control by DNS-01 and holds one wildcard certificate,
`*.home.hefker.dev`. Nothing is reachable from the internet: public DNS holds
no address for these names, only the challenge record.

## Considered options

- **`<service>.home.arpa` over plain HTTP, a private CA added later** (the
  first ruling, HefKer/nixos-issues#94 and #201). Dropped: no public authority
  can issue for `home.arpa`, so the first service needing HTTPS would mean
  installing a root on every device by hand, with TVs and guests never covered,
  and a root that can sign for any name sitting on every phone.
- **Tailscale's `ts.net` certificates.** Rejected: household devices on the LAN
  are not on the tailnet.
- **One certificate per service** (what Rui does). Rejected: each service name
  would appear in the public certificate logs; the wildcard shows one line.
- **A Cloudflare token on the hub.** Rejected: Cloudflare's narrowest token
  edits every record in `hefker.dev`, so a compromised hub could repoint the
  portfolio site or reroute its mail. Instead `_acme-challenge.home.hefker.dev`
  is a CNAME, set once by hand, to a throwaway zone at a second provider
  (deSEC), and the hub's token writes TXT on that one name only.
- **A public record `*.home.hefker.dev → <LAN address>`.** Deferred: it would
  let a device that bypasses the Pi-holes with its own encrypted DNS resolve
  the names, at the cost of publishing the hub's LAN address. It can be added
  later without renaming anything.

## Consequences

- `.dev` is HTTPS-only in every browser (HSTS preload), so plain HTTP is not a
  fallback and an expired certificate cannot be clicked through: a renewal that
  fails for weeks takes every service down in browsers at once. A
  certificate-age probe alerts well before; there is no second mechanism.
- Renewal needs the internet and the second DNS provider.
- A device using its own encrypted DNS must turn it off at home to reach
  services.
