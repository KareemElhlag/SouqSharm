# Onboarding and auth (stage: Onboarding/Auth)

The Next.js onboarding app now covers every user-facing Identity endpoint: sign-in (existing) plus
registration, email confirmation, password forgot/reset/change, profile, sessions and logout-all
(11 endpoints; web coverage 106 → 117 of 170, see `06-endpoint-coverage.md`). The two remaining
Auth rows, `GET /.well-known/jwks.json` and `GET /.well-known/openid-configuration`, are public
machine documents for other services to verify tokens — deliberately not user screens.

## Screens

| Route              | What it does                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                |
| ------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/`                | Sign in (existing), now with links to create an account and forgot password. Staff land on `/admin/`, merchants on `/vendor/`, customers on `/account`.                                                                                                                                                                                                                                                                                                                                                     |
| `/register`        | Create a customer account (email **and** phone required) or a merchant account (email **or** phone; the team links the store later). Name, password (8–128, backend policy), confirm, terms checkbox, preferred language = active UI language. On success the form signs in once with the just-entered credentials and opens `/account` for email confirmation.                                                                                                                                             |
| `/forgot-password` | Identifier (email or phone) → always the same generic "if an account exists, a code was sent" message (the backend always answers 202; the code goes to the email stored on the account, even when a phone was typed). Reset continues in the same page; the identifier is kept only in memory, never in the address. Resend is paced by a 60s client cooldown.                                                                                                                                             |
| `/reset-password`  | Direct entry with identifier + emailed code + new password. A wrong/expired code and an unknown account answer the same generic message. Success ends every session; sign in again.                                                                                                                                                                                                                                                                                                                         |
| `/account`         | My account for every account type (Admin/Vendor navigation links here; customers land here). Profile summary with email/phone and confirmation badge; customers edit first/last name, city and preferred language (`PUT /me/profile` is individual-only, merchants/staff see why it is read-only). Email confirmation (send/resend with cooldown, confirm code). Change password (this device stays, others are signed out). Signed-in devices with end-session, plus sign out everywhere (both confirmed). |

## Security rules the screens keep

- **No token in the frontend, ever.** Web login puts tokens only in HttpOnly cookies; every call
  goes through the existing transport (same-origin, CSRF header on writes, single-flight refresh).
- Passwords and one-time codes live only in form state, are cleared after every attempt, and are
  never stored, logged, or put in a URL.
- Forgot-password never reveals whether an account exists — same message for known, unknown,
  inactive and cooldown cases, matching the backend contract. Only 429 rate limiting and transport
  failures look different.
- Duplicate email/phone (409), rate limiting (429), server field errors (localized by
  `Accept-Language`), invalid/expired code, already-confirmed email (409) and wrong current
  password are shown distinctly.
- Registration sends `termsVersion: "2026-11"`, the backend's current
  `Identity:Registration` terms version (`TERMS_VERSION` in
  `apps/onboarding/src/features/auth/identity-api.ts`). There is no terms page or version endpoint
  yet, so the constant must change together with the backend setting; a stale value answers
  `ID.Terms.Outdated`. The backend captcha verifier is currently disabled and no captcha widget is
  wired; enabling a real verifier needs a matching frontend widget first.
- Auto sign-in after registration uses the credentials just typed, once, over the normal cookie
  login. If it fails (for example rate limiting), the screen says the account was created and
  points at sign-in instead of pretending.

## Not included

Customer/public storefront screens, Bookables (deferred), native Arabic/Russian review of the new
texts, a terms/privacy page, and a captcha widget.
