import { llms, loader } from 'fumadocs-core/source';
import { defineDocs } from 'fumadocs-mdx/macro';
import { docsRoute } from './shared';
import { absUrl } from './site';

const docs = defineDocs({
  dir: 'content/docs',
  docs: {
    postprocess: { includeProcessedMarkdown: true },
  },
});

export const docsClient = docs.client();

export const source = loader(docs.toFumadocsSource(), {
  baseUrl: docsRoute,
});

export const docsLlms = llms(source, {
  renderUrl: (item) => absUrl(item.url),
  renderPage: async (page) => `# ${page.data.title} (${page.url})

${await page.data.getText('processed')}`,
});
