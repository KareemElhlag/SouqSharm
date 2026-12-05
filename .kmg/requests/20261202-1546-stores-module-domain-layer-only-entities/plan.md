<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: Stores module — Domain layer only

## Goal and scope
New project SouqSharm.Stores.Domain (depends on SharedKernel only) + SouqSharm.Stores.Domain.UnitTests. Store aggregate
(status machine Draft/Active/Suspended/Closed with a status log: reason, actor, time), owner membership (one Owner, role
enum ready for staff), profile (name/description as LocalizedText + source language) with an edit that needs team
approval while the approved profile stays visible, capabilities (flags, defaults from the category, team can change),
category (AllowsDirectContact, default capabilities), direct contact only for allowed categories, location, currency
(store currency; change refused once listings exist), Allows360Media flag, CanPublish(capability). Reusable approval
value object in SharedKernel (Approval: Pending/Approved/Rejected + last review).

## Non-goals
No EF, DbContext, migrations, handlers or endpoints. No User suspension changes (Identity, S3). No listings, variants,
extras or stock (separate aggregates later, referencing StoreId). No media items (S4), no ratings (S7).

## Domain and invariants
Each transition, the suspension log and the approval flow are pinned by unit tests in SouqSharm.Stores.Domain.UnitTests;
Approval by SharedKernel.UnitTests. Activate needs an approved profile and a linked owner. Closed is final.

## Contracts
Domain only: public methods return Result; domain events (StoreCreated, StoreActivated, StoreSuspended, StoreRestored,
StoreClosed, StoreOwnerLinked, StoreOwnerUnlinked, StoreCapabilitiesChanged, StoreCategoryChanged,
StoreProfileEditSubmitted, StoreProfileEditApproved, StoreProfileEditRejected).

## Persistence and migration
None in this request (domain only). Decision 4 "translations as rows" is a persistence mapping of LocalizedText (later).

## Security and isolation
Actor ids are passed in by the application (staff user id); every suspension/restore/close records actor and reason.

## Errors and messages
Stores.errors.json (prefix STR, en/ar/ru); SharedKernel: SK.Approval.NotPending, SK.Approval.ReasonRequired (1.5.0).

## Test plan
Unit tests for every class: allowed and forbidden transitions, suspension records, approval (approve/reject/stale
revision/one pending at a time), capabilities defaults and CanPublish, direct contact rule, currency rule, catalog
consistency. Architecture: Stores.Domain references only SharedKernel.

## Time and dependencies
All times passed in (IClock in the application later). No external dependencies.

## Documentation plan
`SouqSharm-BackEnd/SouqSharm/docs/build/15-stores-domain.md` (new), `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
Not wired into the host yet; revert = drop the branch.
