import { AuthShell } from '../../src/features/entry/auth-shell';
import { ForgotPasswordForm } from '../../src/features/password';

export default function Page() {
  return (
    <AuthShell>
      <ForgotPasswordForm />
    </AuthShell>
  );
}
