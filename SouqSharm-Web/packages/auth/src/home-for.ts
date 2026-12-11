import type { AccountType } from './schemas';

/**
 * Where an account lands after sign-in. The dashboards live on the same origin as the sign-in page, so this is a
 * path, never a URL taken from the request: there is nothing for an attacker to redirect to.
 * Individual (customer) accounts have no dashboard; they land on their account page in the onboarding app
 * (profile, email confirmation, password, devices).
 */
export function homeFor(accountType: AccountType): string {
  switch (accountType) {
    case 'staff':
      return '/admin/';
    case 'merchant':
      return '/vendor/';
    case 'individual':
      return '/account';
  }
}
