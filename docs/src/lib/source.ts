import { llms, loader } from 'fumadocs-core/source';
import { defineDocs } from 'fumadocs-mdx/macro';
import { docsRoute } from './shared';
import { absUrl, basePath } from './site';

const docs = defineDocs({
  dir: 'content/docs',
  docs: {
    postprocess: { includeProcessedMarkdown: true },
  },
});

export const docsClient = docs.client();

/**
 * Loads the MDX of the docs page at a browser path such as /Borderless/docs/usage/. Awaited before hydration: a page
 * that suspends while hydrating gets re-rendered from scratch, which repaints it and delays LCP.
 */
export async function preloadDocsPage(pathname: string) {
  const rest = pathname.slice(basePath.length);
  if (rest !== docsRoute && !rest.startsWith(`${docsRoute}/`)) return;
  const slug = rest.slice(docsRoute.length).replace(/^\/+|\/+$/g, '');
  const page = docsClient.getPage(slug ? `${slug}.mdx` : 'index.mdx') ?? docsClient.getPage(`${slug}/index.mdx`);
  // a failed chunk shows up when the page renders; hydration itself must go on
  await page?.preload().catch(() => undefined);
}

export const source = loader(docs.toFumadocsSource(), {
  baseUrl: docsRoute,
});

export const docsLlms = llms(source, {
  renderUrl: (item) => absUrl(item.url),
  renderPage: async (page) => `# ${page.data.title} (${page.url})

${await page.data.getText('processed')}`,
});
