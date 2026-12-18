// Serves dist/client under the site base path, like GitHub Pages: bun scripts/serve.ts [port] [dir]
import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname, join, normalize } from 'node:path';

const port = Number(process.argv[2] ?? 4173);
const root = normalize(join(process.cwd(), process.argv[3] ?? 'dist/client'));
const base = new URL(process.env.SITE_URL ?? 'https://venipa.github.io/Borderless').pathname.replace(/\/+$/, '');

const types: Record<string, string> = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.json': 'application/json',
  '.txt': 'text/plain; charset=utf-8',
  '.md': 'text/markdown; charset=utf-8',
  '.xml': 'application/xml',
  '.png': 'image/png',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
};

createServer(async (req, res) => {
  const { pathname } = new URL(req.url ?? '/', 'http://localhost');
  const notFound = () => res.writeHead(404, { 'Content-Type': 'text/plain' }).end('Not found');
  if (!pathname.startsWith(`${base}/`)) return notFound();

  const target = normalize(join(root, decodeURIComponent(pathname.slice(base.length + 1))));
  if (!target.startsWith(root)) return notFound();

  const info = await stat(target).catch(() => null);
  // a directory without trailing slash redirects, as on GitHub Pages
  if (info?.isDirectory() && !pathname.endsWith('/')) {
    return res.writeHead(301, { Location: `${pathname}/` }).end();
  }

  const file = info?.isDirectory() ? join(target, 'index.html') : target;
  if (!(await stat(file).catch(() => null))?.isFile()) return notFound();

  res.writeHead(200, { 'Content-Type': types[extname(file)] ?? 'application/octet-stream' });
  createReadStream(file).pipe(res);
}).listen(port, () => console.log(`http://localhost:${port}${base}/`));
