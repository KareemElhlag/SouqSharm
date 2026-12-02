<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Review: Stores module — Domain layer only

## Plan conformance
As planned, in three commits on feature/stores-domain (from develop e1c90ca): 27f4dc7 Approval in SharedKernel;
4f3e72a project, ids, enums, StoreNumber, StoreCategory, Stores.errors.json; 83c74ce Store aggregate (status machine +
log, owner membership, profile revisions with approval, capabilities, category, contact, location, currency, 360 flag,
CanPublish, events). No EF, handlers or endpoints. Variants/extras/stock not started; they will reference StoreId and ask
Store.CanPublish, so nothing in the aggregate blocks them.

## Architecture and layering
SouqSharm.Stores.Domain references SharedKernel only (9 architecture rules added for the new assembly). Store never
references Identity types: owner and actors are plain Guids. Category is its own aggregate; Store keeps its id only.

## Correctness and invariants
Draft -> Active needs an approved profile and an owner; Active -> Suspended needs a reason; Suspended -> Active (Restore)
re-checks the go-live rules; Close from any open state; Closed refuses every change. Each status change is logged
(from, to, reason, actor, time). One pending profile edit at a time; approval needs the current revision id and all of
ar/en/ru; the approved profile stays until a new one is approved. Unlink owner refused while Active (transfer instead).
Direct contact only when the store's category allows it; changing to a category that forbids it clears the contact.
Currency change refused when the caller says listings exist.

## Security and isolation
Every suspension/restore/close/link records the actor id supplied by the application (staff id from the token later).
Reasons are trimmed and length-limited (1000). No secrets or personal data beyond the store contact.

## Contracts and errors
Stores.errors.json 1.0.0, prefix STR, 22 keys en/ar/ru, consistency test against StoresErrorCodes. SharedKernel catalog
1.5.0 (+SK.Approval.NotPending, SK.Approval.ReasonRequired). 13 domain events.

## Time, performance and reliability
No clock calls: every time is passed in. Collections are small (status log grows only with status changes).

## Tests
+84 tests: Approval (5), catalog consistency, StoreCategory, StoreNumber, StoreLifecycle, StoreOwner, StoreProfileApproval,
StoreSettings, StoreValues; architecture rules for the new assembly. VS: Rebuild 23/23 0 warnings, 485/485 passed.

## Findings and decisions
- Decision (own): added STR.Owner.RequiredWhileActive and Store.TransferOwner so an active store is never left without an
  owner; unlink is allowed only outside Active.
- Decision (own): profile name max 150, description max 2000, status reason max 1000.
- Decision (own): ChangeCategory keeps the store's capabilities (the category only gives defaults at creation).
- Decision (own): the first profile is submitted as a revision at creation; Store.Profile stays null until approved.
- kmg no-blocking-async flagged `SharedKernel.Results.Result` in TestData (false positive on ".Result"); rewritten with a
  using, rebuilt and re-run 485/485, commit amended (local only).
