import { AuthShell } from '../../src/features/entry/auth-shell';
import { RegisterForm } from '../../src/features/register';

export default function Page() {
  return (
    <AuthShell>
      <RegisterForm />
    </AuthShell>
  );
}
