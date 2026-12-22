import { createHash } from 'node:crypto';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { tanstackStart } from '@tanstack/react-start/plugin/vite';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { fumadocsMdx } from 'fumadocs-mdx/vite';
import { defineConfig, runnerImport, type Plugin } from 'vite';

const DEFAULT_SITE_URL = 'https://venipa.github.io/Borderless';
const siteUrl = (process.env.SITE_URL || DEFAULT_SITE_URL).replace(/\/+$/, '');
// Analytics only when the build has a site id (CI secret); local builds stay untracked.
const rybbitSiteId = (process.env.RYBBIT_SITE_ID ?? '').trim();
if (rybbitSiteId && !/^[\w-]+$/.test(rybbitSiteId)) throw new Error('RYBBIT_SITE_ID has unexpected characters');
console.log(rybbitSiteId ? 'rybbit analytics: on' : 'rybbit analytics: off (no RYBBIT_SITE_ID)');
const base = `${new URL(siteUrl).pathname.replace(/\/+$/, '')}/`;
// Sites like Discord and X cache a card by its URL; a new screenshot or layout gets a new URL.
const ogVersion = createHash('sha256')
  .update(await readFile(join(process.cwd(), 'public/app-screenshot-1.png')))
  .update(await readFile(join(process.cwd(), 'src/lib/og.tsx')))
  .digest('hex')
  .slice(0, 8);

const loadModule = async <T,>(file: string) =>
  (await runnerImport<T>(file, { plugins: [fumadocsMdx()], resolve: { tsconfigPaths: true } })).module;

const { docsLlms, source } = await loadModule<typeof import('./src/lib/source')>('./src/lib/source.ts');
const { getPageImageUrl } = await loadModule<typeof import('./src/lib/shared')>('./src/lib/shared.ts');

/** The page's h2 headings, outside code fences. Read from the file: the source runner is closed by now. */
async function pageHeadings(page: ReturnType<typeof source.getPages>[number]) {
  const text = (await readFile(join(process.cwd(), 'content/docs', page.path), 'utf8')).replace(/```[\s\S]*?```/g, '');
  return [...text.matchAll(/^## (.+)$/gm)].map((m) => m[1]!.replace(/[*`]/g, '').trim()).slice(0, 3);
}

// Prerender stores responses as text, which corrupts images, so the OG cards are written into public/og.
function ogImages(): Plugin {
  let done = false;

  return {
    name: 'borderless:og-images',
    apply: 'build',
    async buildStart() {
      if (done) return;
      done = true;
      const { renderDocsOg, renderHomeOg } = await loadModule<typeof import('./src/lib/og')>('./src/lib/og.tsx');
      const out = join(process.cwd(), 'public');
      const write = async (url: string, data: Uint8Array) => {
        const file = join(out, url);
        await mkdir(dirname(file), { recursive: true });
        await writeFile(file, data);
      };

      await write('og/home.png', await renderHomeOg());
      for (const page of source.getPages()) {
        await write(
          getPageImageUrl(page).url,
          await renderDocsOg({
            title: page.data.title,
            description: page.data.description,
            section: page.path.includes('/') ? page.path.split('/')[0] : undefined,
            chips: await pageHeadings(page),
            host: siteUrl.replace(/^https?:\/\//, ''),
          }),
        );
      }
    },
  };
}

// staticFunctionMiddleware fetches its cached JSON from the domain root, which 404s under a base path.
function staticFnBasePath(): Plugin {
  const prefix = JSON.stringify(base.replace(/\/$/, ''));
  const needle = 'return fetch(url, { method: "GET" })';

  return {
    name: 'borderless:static-fn-base-path',
    enforce: 'pre',
    transform(code, id) {
      if (!id.includes('start-static-server-functions') || !code.includes('fetchItem')) return;
      if (!code.includes(needle)) {
        this.error('static function middleware changed: update staticFnBasePath in vite.config.ts');
      }
      return code.replace(needle, `return fetch(${prefix} + url, { method: "GET" })`);
    },
  };
}

const llmsFiles = await docsLlms.files();

export default defineConfig({
  base,
  define: {
    'import.meta.env.VITE_SITE_URL': JSON.stringify(siteUrl),
    'import.meta.env.VITE_RYBBIT_SITE_ID': JSON.stringify(rybbitSiteId),
    'import.meta.env.VITE_OG_VERSION': JSON.stringify(ogVersion),
  },
  server: { port: 3000 },
  plugins: [
    fumadocsMdx(),
    tailwindcss(),
    ogImages(),
    staticFnBasePath(),
    tanstackStart({
      prerender: { enabled: true, crawlLinks: true, failOnError: true },
      pages: ['/', '/api/search', '/sitemap.xml', '/robots.txt', ...llmsFiles].map((path) => ({ path })),
    }),
    react(),
  ],
  resolve: {
    tsconfigPaths: true,
    alias: { tslib: 'tslib/tslib.es6.js' },
  },
});
