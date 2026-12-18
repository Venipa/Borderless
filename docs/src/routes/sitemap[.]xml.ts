import { execFileSync } from 'node:child_process';
import { createFileRoute } from '@tanstack/react-router';
import { absUrl } from '@/lib/site';
import { noindexDocs } from '@/lib/shared';
import { source } from '@/lib/source';

const today = () => new Date().toISOString().slice(0, 10);

// Falls back to the build date when git history is unavailable.
function lastCommit(file: string): string {
  try {
    const date = execFileSync('git', ['log', '-1', '--format=%cI', '--', file], { encoding: 'utf8' }).trim();
    return date ? date.slice(0, 10) : today();
  } catch {
    return today();
  }
}

export const Route = createFileRoute('/sitemap.xml')({
  server: {
    handlers: {
      GET: () => {
        const entries = [
          { path: '/', lastmod: today() },
          ...source
            .getPages()
            .filter((page) => !noindexDocs.has(page.url))
            .map((page) => ({ path: `${page.url}/`, lastmod: lastCommit(`content/docs/${page.path}`) })),
        ];
        const urls = entries
          .map((e) => `  <url><loc>${absUrl(e.path)}</loc><lastmod>${e.lastmod}</lastmod></url>`)
          .join('\n');

        return new Response(
          `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls}\n</urlset>\n`,
          { headers: { 'Content-Type': 'application/xml; charset=utf-8' } },
        );
      },
    },
  },
});
