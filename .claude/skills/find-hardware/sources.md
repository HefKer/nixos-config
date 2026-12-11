# Sources

Where `find-hardware` reads prices, and the **rung** of the fetch ladder each shop answers
on. Probed 2026-11-24, re-probed across a Black Friday sweep 2026-11-27. When a rung fails, try the next one, then correct the row and its
date.

## The fetch ladder

1. **curl**, with a desktop browser's `-A` user agent.
2. **Headless Chromium**, on a throwaway profile in the scratchpad:
   `timeout 40 chromium --headless=new --disable-gpu --user-data-dir=<scratchpad>/chr
   --user-agent='<desktop Chrome UA>' --virtual-time-budget=8000 --dump-dom '<url>'`.
   The default headless user agent is refused; a desktop one passes.
3. **Caged Chromium**: [`caged-read`](caged-read)` OUTDIR NAME=URL...` opens each page in
   a real Chromium inside a headless cage and writes its visible text to
   `OUTDIR/NAME.txt`. It passes the bot walls that refuse rungs 1 and 2, and a subagent
   can run it.
4. **Logged-in Chromium**, through the `claude-in-chrome` skill, on the user's dedicated
   profile. Read at a human's pace: one search, then the listings worth opening.
5. **Hand-off**: give the user the search link, and judge what they paste back.

Pace every shop: a burst of searches gets the session refused (Amazon answered "Something
went wrong" on both rungs after one run's worth of queries; PCPartPicker returned empty
pages after about ten). Space requests out, and batch a need's models into few searches.

A **sweep** (many shops inside a sale window) fans out: one subagent per shop group, each
given its own scratchpad subfolder, since rung 3 lets a subagent read every shop but the
logged-in ones.

A price is **read** from the listing page, or **reported** from a search row, snippet or
aggregator; say which beside every price. A search row can outlive its stock (Walmart) or
show a marketplace seller's price as the shop's own, so a finalist's price, seller and
stock count are read on its product page.

A page counts as read when it yields prices. A 200 with a challenge title ("Just a
moment...", "Error Page") or a near-empty body is a failed rung.

## Shops

| Source | Good for | Rung |
|---|---|---|
| eBay, sold (`&LH_Sold=1&LH_Complete=1&_ipg=60`) | the used **baseline**; resale ranges. Take the median of price + shipping over rows starting "Sold", dropping lots, parts and bundles. A first visit lands on a CAPTCHA the user clears | 4 |
| eBay, active | used and seller-refurbished listings. Storefronts worth reading for drives: goHardDrive, ServerPartDeals, `seagaterecerthdd` (Seagate's own, 2-year Allstate warranty) | 4 (2026-11-30: item pages refused rungs 1–3 with "Error Page"/403; earlier, rung 3 read a listing page; 2026-12-10: search pages also "Error Page" on rung 3) |
| PCPartPicker | new-part price history, compatibility filters | 2 |
| Micro Center | open box, in-store-only prices, and **bundles** (CPU + board + RAM; in-store, one per household, returned only whole). Add `?storeid=<store>` from the private inputs: stock is per store and a bundle sold out at one store can be on the shelf at another. `/product/<id>/x` resolves any product id. Some prices show only in the cart. Stock counts fall within hours in a sale window, so re-read a finalist's before the verdict. Earbuds and IEMs return only if defective, within 15 days (2026-11-29) | 2 |
| Newegg | new, open box, refurbished. Its "Sold by Newegg" filter leaks marketplace sellers, so confirm the seller on the product page. Promo-code and "unlock extra discount" prices show only in the cart | 3 (curl and headless got 403, 2026-11-27); a second visit can land on a CAPTCHA |
| B&H | new, open box. Checkout closes from Friday evening to Saturday evening and on Jewish holidays; prices still show, orders wait | 3 |
| ServerPartDeals | refurbished enterprise drives. Each listing states its condition (`Manufacturer Recertified` or `Seller Refurbished`) and approximate power-on hours; either way the warranty is ServerPartDeals' own, never the manufacturer's. Its eBay, Amazon and Newegg listings are the same drives for about $10 more. `products.json` answers `local_rate_limited`; the collection and search pages carry price and title in an embedded `productVariants` JSON (HTML-escaped), 24 rows a page. No 8 TB SATA in stock 2026-12-10 | 2 |
| goHardDrive (goharddrive.com, and its eBay and Amazon stores) | refurbished enterprise drives with a 3–5 year reseller warranty. "0 power-on hours" means the counter was reset; the listing states no age. A search row keeps its price after the stock is gone, so read the product page ("Currently Unavailable", 2026-12-10); product pages answer curl, search needs rung 3. Its own Amazon listing can be $60 under its site | 3 |
| Amazon | new, Renewed, Warehouse. Official Thermalright listings are titled "Thermalrlght". Search titles can be the brand alone, so match by ASIN. The "Black Friday Deal" badge is on search rows. A Renewed listing carries a 90-day guarantee unless the seller's bullets state more. Check the seller: a low price is often a third party | 1 for product pages, with `--compressed` (without it curl gets gzip bytes; some still return empty: then 2); search is 2: rung 3 got a page with no body (2026-11-29), headless read the rows; rung 3 walls at `/checkpoint` after about 2 product pages (2026-11-30) |
| diskprices.com | Amazon drives ranked by $/TB | 1 |
| Dell.com | Dell and Alienware monitors and machines at Dell's own sale price | 3 for search rows; product pages failed to load (2026-11-27) |
| Dell Refurbished (dellrefurbished.com) | ex-lease OptiPlex and Latitude, with warranty | 1 |
| Samsung.com, HP.com | the maker's own price and sell-outs | 3 for Samsung; 1 for HP |
| Costco, Sam's Club | prebuilt PCs, monitors, UPSes, at member prices. Neither sells GPUs, RAM kits, PSUs or internal drives online. Warehouse-only prices stay blank without a sign-in | 3 |
| Builders direct: CyberPowerPC, Skytech, iBuyPower | prebuilts, built to order with a two-week lead | 3 |
| Slickdeals | whether a "deal" is one: read the thread's votes and comments, and its date (a price standing for a month is no sale price). Thread pages carry the store, final price and code. Search (`newsearch.php`) redirects, so curl needs `-L` | 1 |
| Reddit JSON (`old.reddit.com/r/<sub>/new.json`): buildapcsales, homelabsales, hardwareswap | deals as they post; used gear from vetted traders | 4 untested; old Reddit redirects to a login page, www JSON is 403 and rung 3 is blocked (2026-11-29) |
| ServeTheHome forums, Great Deals | server and homelab deals | 1 |
| labgopher.com | used servers ranked from eBay | 1 |
| Craigslist, OfferUp | local used; search on the private zip and radius | 1 |
| ShopGoodwill | untested lots | 1 |
| Linsoul, HiFiGo, Shenzhen Audio | IEMs and DACs at source prices, shipped from China in 1–3 weeks. Shopify: `/products/<handle>.js` gives price, compare-at and stock. Returns cost money: Linsoul 7 days sealed (35% fee opened), HiFiGo 7 days unused (30% fee), Shenzhen Audio 30 days (10% fee after day 7); buyer pays return postage. Their Amazon listings are the same price with Amazon returns | 1 for `.js`, until a burst gets the IP a 403 "Verifying your connection"; then 3 (2026-11-29) |
| AliExpress | mini-PCs, adapters and phone accessories at source prices; weeks of shipping, weak returns. Many Amazon listings are the same factory product: match by shared ad photos. Item pages show the default variant's price, so pick the model's; a "$1.09" price is the one-time new-shopper deal | 2 for search (`aliexpress.us/w/wholesale-<query>.html`; curl and caged-read hit a slider CAPTCHA) and item pages (3 also reads items; curl gets an empty 302), 2026-12-07 |
| Facebook Marketplace | local used | 5, always: build the link (query, radius, price cap, newest first) and the user skims it |
| Best Buy | open box. Category, facet and keyword search pages load (search loaded 2026-11-29, sometimes after a "Loading..." retry). Many listings are marketplace sellers. Holiday purchases return until Jan 15 | 3 |
| camelcamelcamel (`camelcamelcamel.com/product/<ASIN>`) | Amazon price history: lowest ever, average, and the date a price was first hit | 3 |
| Walmart | new, refurbished. Mostly marketplace sellers (Newegg resells there at its own prices); search rows keep showing prices for listings that are out of stock | 3 |
| Woot | new, refurbished | 2 untested; curl returns a shell page |
