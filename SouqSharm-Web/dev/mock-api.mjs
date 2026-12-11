// MOCK of the SouqSharm API for browser checks. It is NOT the backend: it imitates only the cookie names,
// the CSRF rule and the response shapes read from the backend code, so the web apps can be driven in a browser
// before a real API is available. A result obtained against this file is "mock", never "verified against the API".
import { createServer } from 'node:http';

const PORT = Number(process.env.MOCK_API_PORT ?? 5080);
const users = {
  'staff@test': {
    type: 'staff',
    name: 'Nour Staff',
    permissions: ['stores.manage', 'catalog.manage'],
  },
  'nostores@test': { type: 'staff', name: 'Sami Support', permissions: ['catalog.manage'] },
  'merchant@test': { type: 'merchant', name: 'Blue Beam', permissions: [] },
  'customer@test': { type: 'individual', name: 'Layla', permissions: [] },
};
const PASSWORD = 'pw-test-1';
const sessions = new Map();
const statuses = ['Draft', 'Active', 'Active', 'Suspended', 'Closed'];
const stores = Array.from({ length: 47 }, (_, i) => ({
  id: `00000000-0000-0000-0000-${String(i + 1).padStart(12, '0')}`,
  number: `SS-${100001 + i}`,
  categoryId: '11111111-1111-1111-1111-111111111111',
  status: statuses[i % statuses.length],
  name: i % 7 === 6 ? null : { ar: `متجر الأزرق ${i + 1}`, en: `Blue Store ${i + 1}` },
  ownerUserId: null,
  hasPendingEdit: i % 5 === 0,
  pendingMedia: i % 4 === 0 ? 2 : 0,
  createdAtUtc: new Date(Date.UTC(2026, 10, 1 + (i % 28), 9)).toISOString(),
}));

const cookies = (req) =>
  Object.fromEntries(
    (req.headers.cookie ?? '')
      .split('; ')
      .filter(Boolean)
      .map((p) => {
        const i = p.indexOf('=');
        return [p.slice(0, i), p.slice(i + 1)];
      }),
  );
const problem = (res, status, code, message) => {
  res.writeHead(status, {
    'content-type': 'application/problem+json',
    'x-trace-id': `mock-${Date.now()}`,
  });
  res.end(
    JSON.stringify({
      status,
      code,
      title: code,
      message,
      traceId: `mock-${Date.now()}`,
      timestamp: new Date().toISOString(),
    }),
  );
};
const json = (res, status, body, headers = {}) => {
  res.writeHead(status, { 'content-type': 'application/json', ...headers });
  res.end(body === undefined ? undefined : JSON.stringify(body));
};
const setCookies = (token, csrf) => [
  `__Host-ss_at=${token}; Path=/; HttpOnly; Secure; SameSite=Strict`,
  `__Secure-ss_rt=${token}; Path=/api/identity/auth; HttpOnly; Secure; SameSite=Strict`,
  `__Host-ss_csrf=${csrf}; Path=/; Secure; SameSite=Strict`,
];
const clearCookies = [
  '__Host-ss_at=; Path=/; Max-Age=0; HttpOnly; Secure; SameSite=Strict',
  '__Secure-ss_rt=; Path=/api/identity/auth; Max-Age=0; HttpOnly; Secure; SameSite=Strict',
  '__Host-ss_csrf=; Path=/; Max-Age=0; Secure; SameSite=Strict',
];

createServer((req, res) => {
  const url = new URL(req.url, 'http://x');
  const path = url.pathname.replace(/^\/api/, '');
  const jar = cookies(req);
  const session = sessions.get(jar['__Host-ss_at']);
  const chunks = [];
  req.on('data', (c) => chunks.push(c));
  req.on('end', () => {
    const body = chunks.length ? JSON.parse(Buffer.concat(chunks).toString() || '{}') : {};
    if (req.method !== 'GET' && session && req.headers['x-csrf-token'] !== jar['__Host-ss_csrf']) {
      return problem(res, 403, 'csrf.invalid', 'CSRF token missing or wrong.');
    }
    if (path === '/identity/auth/login' && req.method === 'POST') {
      if (body.identifier === 'locked@test')
        return problem(res, 403, 'identity.account_locked', 'Locked.');
      if (body.identifier === 'slow@test') return problem(res, 429, 'rate_limited', 'Slow down.');
      const user = users[body.identifier];
      if (!user || body.password !== PASSWORD || body.clientType !== 'web')
        return problem(res, 401, 'identity.invalid_credentials', 'Wrong credentials.');
      const token = `t${Math.random().toString(16).slice(2)}`;
      const csrf = `c${Math.random().toString(16).slice(2)}`;
      sessions.set(token, { ...user, id: body.identifier });
      return json(
        res,
        200,
        {
          sessionId: token,
          user: { id: body.identifier, accountType: user.type, displayName: user.name },
        },
        { 'set-cookie': setCookies(token, csrf) },
      );
    }
    if (path === '/identity/auth/logout' && req.method === 'POST') {
      sessions.delete(jar['__Host-ss_at']);
      res.writeHead(204, { 'set-cookie': clearCookies });
      return res.end();
    }
    if (path === '/identity/auth/refresh')
      return problem(res, 401, 'identity.refresh_invalid', 'No session.');
    if (!session) return problem(res, 401, 'unauthorized', 'Sign in.');
    if (path === '/identity/me')
      return json(res, 200, {
        account: {
          id: session.id,
          accountType: session.type,
          displayName: session.name,
          isVerified: true,
          preferredLanguage: 'ar',
        },
        email: session.id,
        emailConfirmed: true,
        status: 'Active',
      });
    if (session.type !== 'staff') return problem(res, 403, 'forbidden', 'Staff only.');
    if (path === '/admin/me')
      return json(res, 200, {
        id: session.id,
        name: session.name,
        email: session.id,
        status: 'Active',
        permissions: session.permissions,
      });
    if (path === '/admin/stores') {
      if (!session.permissions.includes('stores.manage'))
        return problem(res, 403, 'forbidden', 'Missing stores.manage');
      if (process.env.MOCK_STORES_FAIL) return problem(res, 500, 'internal', 'Something broke.');
      const q = url.searchParams;
      const size = Math.min(Number(q.get('pageSize') ?? 20), 100);
      const page = Math.max(Number(q.get('page') ?? 1), 1);
      const search = (q.get('search') ?? '').toLowerCase();
      const list = stores.filter(
        (s) =>
          (!q.get('status') || s.status === q.get('status')) &&
          (!q.get('number') || s.number === q.get('number')) &&
          (!search || Object.values(s.name ?? {}).some((n) => n.toLowerCase().includes(search))),
      );
      const totalPages = list.length ? Math.ceil(list.length / size) : 0;
      return json(res, 200, {
        items: list.slice((page - 1) * size, page * size),
        page,
        pageSize: size,
        totalCount: list.length,
        totalPages,
        hasPrevious: page > 1,
        hasNext: page < totalPages,
      });
    }
    return problem(res, 404, 'not_found', 'Unknown mock route.');
  });
}).listen(PORT, '127.0.0.1', () => process.stdout.write(`MOCK api on ${PORT}\n`));
