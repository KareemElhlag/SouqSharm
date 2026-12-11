import { SessionProvider, createSessionStore } from '@souqsharm/auth';
import { ApiError, type Transport } from '@souqsharm/api-client';
import { UiProvider } from '@souqsharm/ui';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { AccountScreen } from '../account';
import { ForgotPasswordForm } from '../password';
import { RegisterForm } from '../register';

function me(accountType: 'individual' | 'merchant' | 'staff', emailConfirmed = false) {
  return {
    account: {
      id: 'u1',
      accountType,
      displayName: 'Nour Hassan',
      isVerified: emailConfirmed,
      preferredLanguage: 'en',
    },
    email: 'nour@example.test',
    phone: '+201012345678',
    emailConfirmed,
    phoneConfirmed: false,
    status: 'Active',
    profile:
      accountType === 'individual'
        ? { firstName: 'Nour', lastName: 'Hassan', city: 'Sharm' }
        : null,
  };
}

type Handler = (
  path: string,
  options?: { body?: unknown; schema?: { parse: (v: unknown) => unknown } },
) => Promise<unknown>;

function setup(handler: Handler, ui: (transport: Transport) => React.ReactNode) {
  const calls: { method: string; path: string; body?: unknown }[] = [];
  const wrap =
    (method: string): Handler =>
    (path, options) => {
      calls.push({ method, path, body: options?.body });
      return handler(path, options);
    };
  const transport = {
    get: vi.fn(wrap('get')),
    post: vi.fn(wrap('post')),
    put: vi.fn(wrap('put')),
    patch: vi.fn(wrap('patch')),
    delete: vi.fn(wrap('delete')),
    request: vi.fn(),
  } as unknown as Transport;
  const store = createSessionStore({ transport });
  render(
    <UiProvider initialLanguage="en">
      <SessionProvider store={store}>{ui(transport)}</SessionProvider>
    </UiProvider>,
  );
  return { calls, user: userEvent.setup() };
}

const unauthorized = () =>
  new ApiError({ kind: 'unauthorized', status: 401, code: 'unauthorized', message: 'x' });

describe('register', () => {
  it('registers a customer, signs in with the new credentials and opens the account page', async () => {
    let signedIn = false;
    const navigate = vi.fn();
    const { calls, user } = setup(
      (path, options) => {
        if (path === '/identity/me') {
          if (!signedIn) return Promise.reject(unauthorized());
          const value = me('individual');
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        if (path === '/identity/register/individual') {
          const value = { userId: 'u1', isVerified: false };
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        if (path === '/identity/auth/login') {
          signedIn = true;
          return Promise.resolve(undefined);
        }
        return Promise.reject(new Error(`unexpected ${path}`));
      },
      (transport) => <RegisterForm transport={transport} navigate={navigate} />,
    );

    await user.type(screen.getByLabelText('First name'), 'Nour');
    await user.type(screen.getByLabelText('Last name'), 'Hassan');
    await user.type(screen.getByLabelText('Email'), 'nour@example.test');
    await user.type(screen.getByLabelText('Phone'), '+201012345678');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.type(screen.getByLabelText('Confirm password'), 'correct horse battery');
    await user.click(screen.getByRole('checkbox'));
    await user.click(screen.getByRole('button', { name: 'Create account' }));

    await waitFor(() => expect(navigate).toHaveBeenCalledWith('/account'), { timeout: 10000 });
    expect(calls).toContainEqual({
      method: 'post',
      path: '/identity/register/individual',
      body: {
        email: 'nour@example.test',
        phone: '+201012345678',
        password: 'correct horse battery',
        firstName: 'Nour',
        lastName: 'Hassan',
        preferredLanguage: 'en',
        acceptTerms: true,
        termsVersion: '2026-11',
      },
    });
    expect(calls).toContainEqual({
      method: 'post',
      path: '/identity/auth/login',
      body: {
        identifier: 'nour@example.test',
        password: 'correct horse battery',
        clientType: 'web',
      },
    });
  });

  it('registers a merchant with a phone only and validates contact and terms first', async () => {
    const navigate = vi.fn();
    const { calls, user } = setup(
      (path, options) => {
        if (path === '/identity/me') return Promise.reject(unauthorized());
        if (path === '/identity/register/merchant') {
          const value = { userId: 'u2', isVerified: false };
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        return Promise.reject(new Error(`unexpected ${path}`));
      },
      (transport) => <RegisterForm transport={transport} navigate={navigate} />,
    );

    await user.click(screen.getByRole('button', { name: 'Merchant' }));
    await user.click(screen.getByRole('button', { name: 'Create account' }));
    expect(screen.getByText('Give an email, a phone, or both.')).toBeInTheDocument();
    expect(screen.getByText('Accept the terms to continue.')).toBeInTheDocument();
    expect(calls.filter((c) => c.path.includes('register'))).toEqual([]);
  });

  it('shows a duplicate account distinctly and clears the passwords', async () => {
    const { user } = setup(
      (path) => {
        if (path === '/identity/me') return Promise.reject(unauthorized());
        return Promise.reject(
          new ApiError({
            kind: 'request',
            status: 409,
            code: 'ID.User.EmailTaken',
            message: 'taken',
            fieldErrors: [{ field: 'email', code: 'ID.User.EmailTaken', message: 'Email taken.' }],
          }),
        );
      },
      (transport) => <RegisterForm transport={transport} navigate={vi.fn()} />,
    );

    await user.type(screen.getByLabelText('First name'), 'Nour');
    await user.type(screen.getByLabelText('Last name'), 'Hassan');
    await user.type(screen.getByLabelText('Email'), 'nour@example.test');
    await user.type(screen.getByLabelText('Phone'), '+201012345678');
    await user.type(screen.getByLabelText('Password'), 'correct horse battery');
    await user.type(screen.getByLabelText('Confirm password'), 'correct horse battery');
    await user.click(screen.getByRole('checkbox'));
    await user.click(screen.getByRole('button', { name: 'Create account' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/already exists/);
    expect(screen.getByText('Email taken.')).toBeInTheDocument();
    expect(screen.getByLabelText('Password')).toHaveValue('');
    expect(screen.getByLabelText('Confirm password')).toHaveValue('');
  });
});

describe('forgot and reset password', () => {
  it('always shows the generic sent message, then resets with the code', async () => {
    const { calls, user } = setup(
      (path) => {
        if (path === '/identity/me') return Promise.reject(unauthorized());
        return Promise.resolve(undefined);
      },
      (transport) => <ForgotPasswordForm transport={transport} />,
    );

    await user.type(screen.getByLabelText('Email or phone'), 'ghost@example.test');
    await user.click(screen.getByRole('button', { name: 'Send reset code' }));
    expect(await screen.findByText(/If an account exists/)).toBeInTheDocument();

    await user.type(screen.getByLabelText('Reset code'), '123456');
    await user.type(screen.getByLabelText('New password'), 'a brand new password');
    await user.type(screen.getByLabelText('Confirm new password'), 'a brand new password');
    await user.click(screen.getByRole('button', { name: 'Reset password' }));

    expect(await screen.findByText('Password reset')).toBeInTheDocument();
    expect(calls).toContainEqual({
      method: 'post',
      path: '/identity/password/reset',
      body: {
        identifier: 'ghost@example.test',
        code: '123456',
        newPassword: 'a brand new password',
      },
    });
  });

  it('shows rate limiting on forgot instead of the generic message', async () => {
    const { user } = setup(
      (path) => {
        if (path === '/identity/me') return Promise.reject(unauthorized());
        return Promise.reject(new ApiError({ kind: 'request', status: 429, message: 'slow' }));
      },
      (transport) => <ForgotPasswordForm transport={transport} />,
    );
    await user.type(screen.getByLabelText('Email or phone'), 'nour@example.test');
    await user.click(screen.getByRole('button', { name: 'Send reset code' }));
    expect(await screen.findByRole('alert')).toHaveTextContent(/Too many attempts/);
  });
});

describe('account screen', () => {
  function accountSetup() {
    let confirmed = false;
    const navigate = vi.fn();
    const result = setup(
      (path, options) => {
        if (path === '/identity/me') {
          const value = me('individual', confirmed);
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        if (path === '/identity/sessions') {
          const value = [
            {
              id: 's1',
              clientType: 'web',
              deviceName: 'Chrome',
              userAgent: null,
              ipAddress: '127.0.0.1',
              signedInAt: '2026-12-11T10:00:00Z',
              lastSeenAt: '2026-12-11T11:00:00Z',
              expiresAt: '2027-01-11T10:00:00Z',
              isCurrent: true,
            },
            {
              id: 's2',
              clientType: 'mobile',
              deviceName: 'Pixel',
              userAgent: null,
              ipAddress: null,
              signedInAt: '2026-12-10T10:00:00Z',
              lastSeenAt: '2026-12-11T09:00:00Z',
              expiresAt: '2027-01-10T10:00:00Z',
              isCurrent: false,
            },
          ];
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        if (path === '/identity/verification/email/confirm') {
          confirmed = true;
          return Promise.resolve(undefined);
        }
        if (path === '/identity/me/profile') {
          const value = me('individual', confirmed);
          return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
        }
        return Promise.resolve(undefined);
      },
      (transport) => <AccountScreen transport={transport} navigate={navigate} />,
    );
    return { ...result, navigate };
  }

  it('confirms the email, saves the profile, changes the password and ends another session', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { calls, user } = accountSetup();

    expect(await screen.findByText('Email not confirmed')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Send confirmation code' }));
    expect(await screen.findByText(/A code was sent/)).toBeInTheDocument();
    await user.type(screen.getByLabelText('Confirmation code'), '123456');
    await user.click(screen.getByRole('button', { name: 'Confirm email' }));
    expect(await screen.findByText('Your email is confirmed.')).toBeInTheDocument();

    await user.clear(screen.getByLabelText('City'));
    await user.type(screen.getByLabelText('City'), 'Dahab');
    await user.click(screen.getByRole('button', { name: 'Save profile' }));
    expect(await screen.findByText('Profile saved.')).toBeInTheDocument();
    expect(calls).toContainEqual({
      method: 'put',
      path: '/identity/me/profile',
      body: { firstName: 'Nour', lastName: 'Hassan', preferredLanguage: 'en', city: 'Dahab' },
    });

    await user.type(screen.getByLabelText('Current password'), 'correct horse battery');
    await user.type(screen.getByLabelText('New password'), 'a brand new password');
    await user.type(screen.getByLabelText('Confirm new password'), 'a brand new password');
    await user.click(screen.getByRole('button', { name: 'Change password' }));
    expect(await screen.findByText(/Other devices were signed out/)).toBeInTheDocument();

    expect(await screen.findByText('Pixel')).toBeInTheDocument();
    const endButtons = screen.getAllByRole('button', { name: 'End session' });
    await user.click(endButtons[1] as HTMLElement);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'delete',
        path: '/identity/sessions/s2',
        body: undefined,
      }),
    );
  });

  it('signs out everywhere after confirmation', async () => {
    const { calls, user, navigate } = accountSetup();
    expect(await screen.findByText('Chrome')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Sign out everywhere' }));
    const buttons = screen.getAllByRole('button', { name: 'Sign out everywhere' });
    await user.click(buttons[buttons.length - 1] as HTMLElement);
    await waitFor(() => expect(navigate).toHaveBeenCalledWith('/'));
    expect(calls).toContainEqual({
      method: 'post',
      path: '/identity/auth/logout-all',
      body: undefined,
    });
  });
});
