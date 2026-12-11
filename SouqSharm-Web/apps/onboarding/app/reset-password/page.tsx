import { AuthShell } from '../../src/features/entry/auth-shell';
import { ResetPasswordForm } from '../../src/features/password';

export default function Page() {
  return (
    <AuthShell>
      <ResetPasswordForm />
    </AuthShell>
  );
}
