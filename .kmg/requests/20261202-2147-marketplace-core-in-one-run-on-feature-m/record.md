# Request 20261202-2147-marketplace-core-in-one-run-on-feature-m  (create-feature)

## R0 Intake (verbatim)
> Marketplace core in one run on feature/marketplace-core (from feature/stores-domain): Users (merchant 1:1 store link, suspend with reason/actor, suspend-all, manual link), Listings/Products (barcode, description, features, color/size variants with stock, extras, computed total stock, one stock command for manual/file/integration with StockMovement log, edit of approved product -> Pending hidden), Offers (per product, offers section by query, coupons later), Reviews (stores/products, optional 360 media no viewer), Commerce (physical cart, checkout -> order + WhatsApp link, statuses Requested/Contacted/Paid/Shipped/Delivered/Cancelled, store currency + estimate), then EF mapping in a separate commit. Build only after each part, tests written not run, no verify/certify until asked.

### R1 Classify - 2026-12-02 21:47:13
class=MAJOR: four new modules (Listings, Reviews, Commerce + Stores application) and Identity account changes

### R2 Blast radius - 2026-12-02 21:47:13
scope=7 entries; layers=['domain', 'application', 'infrastructure', 'tests', 'docs']
