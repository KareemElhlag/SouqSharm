import { SessionProvider, createSessionStore } from '@souqsharm/auth';
import { ApiError, type Transport } from '@souqsharm/api-client';
import { UiProvider } from '@souqsharm/ui';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { SignInForm } from '../sign-in';
import { EntryScreen } from './entry-screen';

function me(accountType: 'staff' | 'merchant' | 'individual') {
  return {
    account: {
      id: '1',
      accountType,
      displayName: 'Nour',
      isVerified: true,
      preferredLanguage: 'en',
    },
    status: 'Active',
  };
}

type Script = {
  /** What GET /identity/me answers before sign-in. */
  before?: 'anonymous' | ReturnType<typeof me>;
  after?: ReturnType<typeof me>;
  login?: Error;
};

function setup(script: Script) {
  let signedIn = false;
  const unauthorized = () =>
    new ApiError({ kind: 'unauthorized', status: 401, code: 'unauthorized', message: 'x' });
  const post = vi.fn((path: string) => {
    if (path === '/identity/auth/login') {
      if (script.login) return Promise.reject(script.login);
      signedIn = true;
    }
    return Promise.resolve(undefined);
  });
  const get = vi.fn((path: string, options?: { schema?: { parse: (v: unknown) => unknown } }) => {
    const current = signedIn
      ? script.after
      : script.before === 'anonymous'
        ? undefined
        : script.before;
    if (path === '/identity/me') {
      if (!current) return Promise.reject(unauthorized());
      return Promise.resolve(options?.schema ? options.schema.parse(current) : current);
    }
    return Promise.resolve({
      id: '1',
      name: 'Nour',
      email: 'n@example.test',
      status: 'Active',
      permissions: [],
    });
  });
  const transport = { get, post, request: vi.fn(), put: vi.fn(), patch: vi.fn(), delete: vi.fn() };
  const store = createSessionStore({ transport: transport as unknown as Transport });
  const navigate = vi.fn();
  render(
    <UiProvider initialLanguage="en">
      <SessionProvider store={store}>
        <SignInForm navigate={navigate} />
      </SessionProvider>
    </UiProvider>,
  );
  return { post, navigate, user: userEvent.setup() };
}

async function fill(
  user: ReturnType<typeof userEvent.setup>,
  id = ' n@example.test ',
  pw = 'pw-1',
) {
  await user.type(await screen.findByLabelText('Email or phone'), id);
  await user.type(screen.getByLabelText('Password'), pw);
  await user.click(screen.getByRole('button', { name: 'Sign in' }));
}

describe('onboarding entry', () => {
  it('renders the shell with a skip link and one main region', () => {
    const store = createSessionStore({
      transport: {
        get: () => Promise.reject(new Error('offline')),
      } as unknown as Transport,
    });
    render(
      <UiProvider initialLanguage="en">
        <SessionProvider store={store}>
          <EntryScreen />
        </SessionProvider>
      </UiProvider>,
    );
    expect(screen.getByRole('link', { name: /skip to content/i })).toBeInTheDocument();
    expect(screen.getByRole('main')).toBeInTheDocument();
  });
});

describe('sign-in form', () => {
  it('asks for both fields before it calls the server', async () => {
    const { post, user } = setup({ before: 'anonymous' });
    await user.click(await screen.findByRole('button', { name: 'Sign in' }));
    expect(screen.getByText('Enter your email or phone number.')).toBeInTheDocument();
    expect(screen.getByText('Enter your password.')).toBeInTheDocument();
    expect(screen.getByLabelText('Email or phone')).toHaveAttribute('aria-invalid', 'true');
    expect(post).not.toHaveBeenCalled();
  });

  it('signs in as a web client and sends staff to /admin/ and merchants to /vendor/', async () => {
    const staff = setup({ before: 'anonymous', after: me('staff') });
    await fill(staff.user);
    await waitFor(() => expect(staff.navigate).toHaveBeenCalledWith('/admin/'));
    expect(staff.post).toHaveBeenCalledWith('/identity/auth/login', {
      body: { identifier: 'n@example.test', password: 'pw-1', clientType: 'web' },
    });
  });

  it('sends a merchant to /vendor/', async () => {
    const merchant = setup({ before: 'anonymous', after: me('merchant') });
    await fill(merchant.user);
    await waitFor(() => expect(merchant.navigate).toHaveBeenCalledWith('/vendor/'));
  });

  it('opens the dashboard at once when the browser is already signed in', async () => {
    const { navigate } = setup({ before: me('staff') });
    await waitFor(() => expect(navigate).toHaveBeenCalledWith('/admin/'));
  });

  it('tells wrong credentials, a locked account and rate limiting apart, and clears the password', async () => {
    for (const [status, text] of [
      [401, /not right/],
      [403, /cannot sign in right now/],
      [429, /Too many attempts/],
    ] as const) {
      const error = new ApiError({ kind: 'request', status, message: 'x' });
      const { user, navigate } = setup({ before: 'anonymous', login: error });
      await fill(user);
      expect(await screen.findByRole('alert')).toHaveTextContent(text);
      expect(screen.getByLabelText('Password')).toHaveValue('');
      expect(navigate).not.toHaveBeenCalled();
      cleanup();
    }
  });

  it('says a customer account has no web dashboard instead of redirecting', async () => {
    const { user, navigate } = setup({ before: 'anonymous', after: me('individual') });
    await fill(user);
    expect(await screen.findByRole('alert')).toHaveTextContent(/mobile app/);
    expect(navigate).not.toHaveBeenCalled();
  });
});
