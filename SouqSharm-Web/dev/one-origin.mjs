// Dev-only single origin: "/" -> Next (3000), "/admin" and "/vendor" -> built dashboards, "/api" -> API (5080).
// Stands in for the reverse proxy a deployment will use, so cookies and CSRF behave as on one HTTPS origin.
// The proxy product for deployment is still an open decision.
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer, request } from 'node:http';
import { extname, join, normalize } from 'node:path';

const PORT = Number(process.env.ORIGIN_PORT ?? 8080);
const root = new URL('../apps/', import.meta.url).pathname;
const types = {
  '.html': 'text/html',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.svg': 'image/svg+xml',
  '.json': 'application/json',
};

function forward(req, res, port) {
  const upstream = request(
    { host: '127.0.0.1', port, path: req.url, method: req.method, headers: req.headers },
    (r) => {
      res.writeHead(r.statusCode ?? 502, r.headers);
      r.pipe(res);
    },
  );
  upstream.on('error', () => {
    res.writeHead(502);
    res.end('upstream down');
  });
  req.pipe(upstream);
}

function serve(res, app, rest) {
  const base = join(root, app, 'dist');
  let file = normalize(join(base, rest));
  if (!file.startsWith(base)) {
    res.writeHead(400);
    return res.end();
  }
  if (!existsSync(file) || statSync(file).isDirectory()) file = join(base, 'index.html'); // deep links
  res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' });
  createReadStream(file).pipe(res);
}

createServer((req, res) => {
  const path = req.url.split('?')[0];
  if (path.startsWith('/api/')) return forward(req, res, 5080);
  for (const app of ['admin', 'vendor']) {
    if (path === `/${app}`) {
      res.writeHead(301, { location: `/${app}/` });
      return res.end();
    }
    if (path.startsWith(`/${app}/`)) return serve(res, app, path.slice(app.length + 2));
  }
  return forward(req, res, 3000);
}).listen(PORT, '127.0.0.1', () => process.stdout.write(`ONE ORIGIN on ${PORT}\n`));
