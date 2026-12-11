// Compares what the web apps expect with the OpenAPI snapshot captured from the running backend.
//   node dev/compose/check-contract.mjs [path-to-openapi-v1.json]
// It reads the snapshot only. It invents nothing: a path or field the snapshot lacks is reported as MISSING.
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const file = resolve(
  process.argv[2] ?? new URL('../../api-contract/openapi-v1.json', import.meta.url).pathname,
);
const doc = JSON.parse(readFileSync(file, 'utf8'));
const rows = [];
const add = (area, check, status, detail = '') => rows.push({ area, check, status, detail });

function deref(node) {
  let current = node;
  for (let i = 0; i < 20 && current?.$ref; i += 1) {
    const parts = current.$ref.replace(/^#\//, '').split('/');
    current = parts.reduce((acc, part) => acc?.[part.replace(/~1/g, '/').replace(/~0/g, '~')], doc);
  }
  return current;
}
function props(schema) {
  const s = deref(schema);
  if (!s) return undefined;
  const merged = { ...(s.properties ?? {}) };
  for (const part of [...(s.allOf ?? []), ...(s.oneOf ?? []), ...(s.anyOf ?? [])])
    Object.assign(merged, props(part) ?? {});
  return merged;
}
const operation = (method, path) => doc.paths?.[path]?.[method.toLowerCase()];
const jsonSchema = (content) =>
  content?.['application/json']?.schema ??
  content?.['application/problem+json']?.schema ??
  Object.values(content ?? {})[0]?.schema;
const responseSchema = (op, code) => jsonSchema(deref(op?.responses?.[code])?.content);
const bodySchema = (op) => jsonSchema(deref(op?.requestBody)?.content);
const lower = (list) => new Set(Object.keys(list ?? {}).map((k) => k.toLowerCase()));

function needFields(area, label, schema, expected) {
  const have = lower(props(schema));
  if (have.size === 0) return add(area, label, 'MISSING', 'no schema properties found');
  const missing = expected.filter((f) => !have.has(f.toLowerCase()));
  add(
    area,
    label,
    missing.length ? 'FAIL' : 'PASS',
    missing.length ? `API lacks: ${missing.join(', ')}` : `${expected.length} fields present`,
  );
  const extra = [...have].filter((f) => !expected.map((e) => e.toLowerCase()).includes(f));
  if (extra.length) add(area, `${label} (extra fields the UI ignores)`, 'INFO', extra.join(', '));
}

function needOperation(area, method, path) {
  const op = operation(method, path);
  add(
    area,
    `${method} ${path} exists`,
    op ? 'PASS' : 'MISSING',
    op ? '' : 'path/method not in the snapshot',
  );
  return op;
}
function statuses(area, op, label, codes) {
  if (!op) return;
  const declared = Object.keys(op.responses ?? {});
  const missing = codes.filter((c) => !declared.includes(c));
  add(
    area,
    `${label} declares ${codes.join('/')}`,
    missing.length ? 'FAIL' : 'PASS',
    `declared: ${declared.join(', ')}`,
  );
}

// ---- sign-in
const login = needOperation('sign-in', 'POST', '/api/identity/auth/login');
if (login) {
  needFields('sign-in', 'login request body', bodySchema(login), [
    'identifier',
    'password',
    'clientType',
  ]);
  statuses('sign-in', login, 'login', ['200', '401', '403', '429']);
}
// ---- session
const me = needOperation('session', 'GET', '/api/identity/me');
if (me) {
  const body = responseSchema(me, '200');
  needFields('session', 'me response', body, ['account', 'status']);
  needFields(
    'session',
    'me.account',
    props(body)?.account ??
      Object.entries(props(body) ?? {}).find(([k]) => k.toLowerCase() === 'account')?.[1],
    ['id', 'accountType', 'displayName', 'isVerified', 'preferredLanguage'],
  );
}
const staffMe = needOperation('session', 'GET', '/api/admin/me');
if (staffMe)
  needFields('session', 'admin/me response', responseSchema(staffMe, '200'), [
    'id',
    'name',
    'email',
    'status',
    'permissions',
  ]);
const refresh = needOperation('session', 'POST', '/api/identity/auth/refresh');
void refresh;
// ---- logout
const logout = needOperation('logout', 'POST', '/api/identity/auth/logout');
statuses('logout', logout, 'logout', ['204']);
// ---- stores
const stores = needOperation('stores', 'GET', '/api/admin/stores');
if (stores) {
  const query = new Map(
    (stores.parameters ?? [])
      .map((p) => deref(p))
      .filter((p) => p.in === 'query')
      .map((p) => [p.name.toLowerCase(), p]),
  );
  for (const name of ['status', 'search', 'number', 'page', 'pageSize']) {
    add(
      'stores',
      `query parameter ${name}`,
      query.has(name.toLowerCase()) ? 'PASS' : 'FAIL',
      query.has(name.toLowerCase()) ? '' : 'not declared',
    );
  }
  const statusParam = deref(query.get('status')?.schema);
  const values = statusParam?.enum ?? deref(statusParam?.oneOf?.[0])?.enum;
  if (values) {
    const expected = ['Draft', 'Active', 'Suspended', 'Closed'];
    const missing = expected.filter(
      (v) => !values.map(String).some((x) => x.toLowerCase() === v.toLowerCase()),
    );
    add(
      'stores',
      'status filter values',
      missing.length ? 'FAIL' : 'PASS',
      `API: ${values.join(', ')}`,
    );
  } else
    add(
      'stores',
      'status filter values',
      'INFO',
      'the snapshot declares no enum (the API accepts a name or number: check by hand)',
    );
  const maxPage = deref(query.get('pagesize')?.schema)?.maximum;
  add(
    'stores',
    'pageSize maximum',
    maxPage === undefined ? 'INFO' : maxPage >= 20 ? 'PASS' : 'FAIL',
    `declared maximum: ${maxPage ?? 'none'}; UI asks for 20`,
  );
  const page = responseSchema(stores, '200');
  needFields('stores', 'page envelope', page, [
    'items',
    'page',
    'pageSize',
    'totalCount',
    'totalPages',
    'hasPrevious',
    'hasNext',
  ]);
  const itemsSchema = deref(
    props(page)?.items ??
      Object.entries(props(page) ?? {}).find(([k]) => k.toLowerCase() === 'items')?.[1],
  );
  needFields('stores', 'store item', itemsSchema?.items, [
    'id',
    'number',
    'categoryId',
    'status',
    'name',
    'ownerUserId',
    'hasPendingEdit',
    'pendingMedia',
    'createdAtUtc',
  ]);
  const statusProp = deref(props(itemsSchema?.items)?.status);
  add(
    'stores',
    'item.status type',
    'INFO',
    statusProp
      ? `${statusProp.type ?? 'ref'}${statusProp.enum ? ` enum ${statusProp.enum.join('/')}` : ''}`
      : 'unknown',
  );
  statuses('stores', stores, 'stores list', ['200', '401', '403']);
}

const width = Math.max(...rows.map((r) => r.check.length));
for (const r of rows)
  process.stdout.write(
    `${r.status.padEnd(7)} ${r.area.padEnd(8)} ${r.check.padEnd(width)} ${r.detail}\n`,
  );
const count = (s) => rows.filter((r) => r.status === s).length;
process.stdout.write(
  `\nOpenAPI ${doc.openapi}, ${Object.keys(doc.paths ?? {}).length} paths | PASS ${count('PASS')} FAIL ${count('FAIL')} MISSING ${count('MISSING')} INFO ${count('INFO')}\n`,
);
process.exit(count('FAIL') + count('MISSING') ? 1 : 0);
