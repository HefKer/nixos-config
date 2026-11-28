# Hardware preferences

The criteria `find-hardware` judges every candidate by. An entry gains the example that
showed it once a purchase has; add new ones the same way.

## Dealbreakers

One failure rules the candidate out.

- **A core part without mainline Linux support**: NIC, storage controller or display
  output. Every host runs NixOS.
- **A used or refurbished drive with no copy behind it.** A drive that is the only copy
  of its data is bought new. In a mirror with an off-site backup, refurbished enterprise
  drives are the default: at or under $25/TB, from a seller who backs at least two years.
  (2026-11-28: helium enterprise drives ran $21–25/TB against $38.60/TB for the cheapest
  new 8 TB NAS drive, at 6–7 years old.)
- **Shipped used gear with no return window or buyer protection.**
- **An unproven seller**: under ~98% feedback or ~50 sales on eBay; an account opened this
  month on a local market.
- **Idle draw over the need's ceiling**, for an always-on role.
- **Audible at idle**, for a role sited in living space.
- **A proprietary part that blocks the planned upgrade**: a non-standard PSU connector,
  RAM soldered below what the need calls for.
- **A price that needs a new store card.**

## Soft ranking

Highest first.

1. **Lowest three-year total**: landed cost + power − resale.
2. **Warranty and return length.**
3. **Condition**: new on sale ≈ manufacturer-refurbished > open box > seller-refurbished >
   used local > used shipped. New is worth paying for where a warranty or wear decides
   the part's life (GPU, UPS battery, OLED panel); second-hand first where it does not
   (drives behind a mirror, scanner, enclosure, an older CPU).
4. **Upgrade room**: a free RAM slot, NVMe plus SATA, a PCIe slot.
5. **Quiet and low idle watts**, beyond the dealbreaker bar.
6. **Well-trodden**: common in homelab circles (ServeTheHome, r/homelab) and on NixOS (a
   nixos-hardware entry). The homelab map's "boring, well-trodden option" applied to
   hardware.
7. **Local pickup** over shipped, at equal price.

## Sale windows

A sale window is spent on real discounts: a line whose price is the standing one waits
for its decision, and so does anything as cheap second-hand later. (Black Friday 2026:
the wallet went to a GPU $60–150 under every other shop; disks and a UPS at everyday
prices were deferred.)

## The seat machine

The machine the user sits at, for games and daily work.

- **AMD graphics**, for the in-kernel Linux driver.
- **A build over a prebuilt**, unless the prebuilt is $150 or more under the same parts
  bought separately, with a standard board and PSU, dual-channel RAM and no lesser CPU
  class. A Windows licence counts for $0.
- **A monitor** is matte (the desk is lit, with a lightbar), driven over DisplayPort, and
  bought where a return is easy: its top refresh rate with VRR is tested on Linux in the
  first week.

## Memberships and bundles

Priced in, case by case.

- A membership's fee is added to the landed cost, unless the user already holds it or
  would use it anyway.
- A bundle is priced as the parts the need calls for, minus a realistic resale of the rest.

## Used and local

- Local markets (Facebook Marketplace, Craigslist, OfferUp) suit gear that can be tested
  on the spot: SFF desktops, cases, coolers, GPUs.
- A Micro Center is inside the pickup radius, so its open-box shelf and in-store-only
  prices are checked on every run.
