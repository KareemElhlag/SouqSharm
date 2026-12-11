// Local fixtures for the disposable database, created through the REAL API (never SQL).
// Runs inside the compose network (node 22 has fetch): docker compose exec onboarding node dev/compose/seed.mjs
// Credentials come from the environment (set by seed.ps1, never printed). Each step reports its own status;
// a refused step is reported as FAIL and the rest continues, so a missing fixture is visible, not faked.
const api = process.env.SEED_API ?? 'http://api:8080/api';
const need = (name) => {
  const value = process.env[name];
  if (!value) throw new Error(`${name} is not set`);
  return value;
};
const report = [];
function note(step, ok, detail = '') {
  report.push({ step, ok });
  process.stdout.write(`${ok ? 'OK  ' : 'FAIL'} ${step}${detail ? ` (${detail})` : ''}\n`);
}

async function call(method, path, { token, body } = {}) {
  const response = await fetch(`${api}${path}`, {
    method,
    headers: {
      'content-type': 'application/json',
      'accept-language': 'en',
      ...(token ? { authorization: `Bearer ${token}` } : {}),
    },
    ...(body === undefined ? {} : { body: JSON.stringify(body) }),
  });
  let data;
  try {
    data = response.status === 204 ? undefined : await response.json();
  } catch {
    data = undefined;
  }
  return { status: response.status, ok: response.ok, data };
}
const why = (r) => `HTTP ${r.status}${r.data?.code ? ` ${r.data.code}` : ''}`;

const login = await call('POST', '/identity/auth/login', {
  body: {
    identifier: need('SEED_ADMIN_EMAIL'),
    password: need('SEED_ADMIN_PASSWORD'),
    clientType: 'mobile',
  },
});
const token = login.data?.accessToken;
note(
  'admin sign-in (bearer, for seeding only)',
  login.ok && Boolean(token),
  login.ok ? '' : why(login),
);
if (!token) process.exit(1);

// Categories
let categories = await call('GET', '/admin/store-categories', { token });
let list = Array.isArray(categories.data) ? categories.data : (categories.data?.items ?? []);
if (categories.ok && list.length === 0) {
  for (const names of [
    { ar: 'مطاعم', en: 'Restaurants', ru: 'Рестораны' },
    { ar: 'غوص وأنشطة بحرية', en: 'Diving and marine', ru: 'Дайвинг' },
  ]) {
    const created = await call('POST', '/admin/store-categories', {
      token,
      body: { names, allowsDirectContact: false, defaultCapabilities: 0 },
    });
    note(`category ${names.en}`, created.ok, created.ok ? '' : why(created));
  }
  categories = await call('GET', '/admin/store-categories', { token });
  list = Array.isArray(categories.data) ? categories.data : (categories.data?.items ?? []);
}
const categoryIds = list.map((c) => c.id).filter(Boolean);
note('store categories available', categoryIds.length > 0, `${categoryIds.length}`);

// Stores
const existing = await call('GET', '/admin/stores?pageSize=1', { token });
const have = existing.data?.totalCount ?? 0;
const wanted = 25;
const ids = [];
if (categoryIds.length > 0 && have < wanted) {
  for (let i = have; i < wanted; i += 1) {
    const created = await call('POST', '/admin/stores', {
      token,
      body: {
        categoryId: categoryIds[i % categoryIds.length],
        currency: 'EGP',
        sourceLanguage: 'ar',
        name: `متجر تجريبي ${i + 1}`,
        description: `Local fixture ${i + 1}`,
      },
    });
    if (created.ok && created.data?.storeId) ids.push(created.data.storeId);
    else {
      note(`create store ${i + 1}`, false, why(created));
      break;
    }
  }
  note('stores created', ids.length > 0, `${ids.length} new, ${have} before`);
} else {
  note('stores created', have >= wanted, `${have} already there`);
}

// Names in all languages for most stores; the last three keep a pending first profile ("waiting for review").
let named = 0;
for (const [index, id] of ids.slice(0, Math.max(0, ids.length - 3)).entries()) {
  const n = have + index + 1;
  const r = await call('PUT', `/admin/stores/${id}/profile`, {
    token,
    body: {
      sourceLanguage: 'ar',
      names: { ar: `متجر الأزرق ${n}`, en: `Blue Store ${n}`, ru: `Синий магазин ${n}` },
      descriptions: null,
    },
  });
  if (r.ok) named += 1;
}
note('store names set (ar, en, ru)', ids.length === 0 || named > 0, `${named}`);

// A few Closed stores so the status filter has more than one value.
let closed = 0;
for (const id of [ids[2], ids[8], ids[14]].filter(Boolean)) {
  const r = await call('POST', `/admin/stores/${id}/close`, {
    token,
    body: { reason: 'local fixture' },
  });
  if (r.ok) closed += 1;
}
note('some stores closed', ids.length === 0 || closed > 0, `${closed}`);

// Staff without stores.manage: proves the Denied state.
if (process.env.SEED_LIMITED_PASSWORD) {
  const r = await call('POST', '/admin/staff', {
    token,
    body: {
      email: need('SEED_LIMITED_EMAIL'),
      phone: need('SEED_LIMITED_PHONE'),
      password: need('SEED_LIMITED_PASSWORD'),
      firstName: 'Limited',
      lastName: 'Staff',
      preferredLanguage: 'en',
      permissions: ['catalog.manage'],
    },
  });
  note('staff without stores.manage', r.ok || r.status === 409, r.ok ? '' : why(r));
}

// Merchant account for role routing. It can sign in only if the API allows an unconfirmed email to sign in.
if (process.env.SEED_MERCHANT_PASSWORD) {
  const r = await call('POST', '/identity/register/merchant', {
    body: {
      email: need('SEED_MERCHANT_EMAIL'),
      phone: need('SEED_MERCHANT_PHONE'),
      password: need('SEED_MERCHANT_PASSWORD'),
      firstName: 'Local',
      lastName: 'Merchant',
      preferredLanguage: 'ar',
      acceptTerms: true,
      termsVersion: '2026-11',
    },
  });
  note('merchant account', r.ok || r.status === 409, r.ok ? '' : why(r));
}

const failed = report.filter((r) => !r.ok).length;
process.stdout.write(`${report.length - failed}/${report.length} steps OK\n`);
process.exit(failed ? 1 : 0);
