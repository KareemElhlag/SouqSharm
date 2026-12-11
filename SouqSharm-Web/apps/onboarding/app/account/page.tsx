import { AuthShell } from '../../src/features/entry/auth-shell';
import { AccountScreen } from '../../src/features/account';

export default function Page() {
  return (
    <AuthShell>
      <AccountScreen />
    </AuthShell>
  );
}
