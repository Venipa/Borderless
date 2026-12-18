import { createFileRoute, notFound } from '@tanstack/react-router';
import { createServerFn } from '@tanstack/react-start';
import { staticFunctionMiddleware } from '@tanstack/start-static-server-functions';
import {
  DocsBody,
  DocsDescription,
  DocsPage,
  DocsTitle,
  MarkdownCopyButton,
  ViewOptionsPopover,
} from 'fumadocs-ui/layouts/docs/page';
import { Suspense, use } from 'react';
import { useMDXComponents } from '@/components/mdx';
import { breadcrumbJsonLd, jsonLdScript, seo } from '@/lib/seo';
import { appName, docsDescription, getPageImageUrl, repoUrl, gitConfig, noindexDocs, seoKeywords } from '@/lib/shared';
import { absUrl, basePath } from '@/lib/site';
import { docsClient, source } from '@/lib/source';

const loadPage = createServerFn({ method: 'GET' })
  .validator((slugs: string[]) => slugs)
  .middleware([staticFunctionMiddleware])
  .handler(async ({ data: slugs }) => {
    const page = source.getPage(slugs);
    if (!page) throw notFound();

    return {
      path: page.path,
      url: page.url,
      title: page.data.title,
      description: page.data.description ?? docsDescription,
      imageUrl: getPageImageUrl(page).url,
    };
  });

export const Route = createFileRoute('/docs/$')({
  component: Page,
  loader: async ({ params }) => {
    const slugs = params._splat?.split('/').filter(Boolean) ?? [];
    const data = await loadPage({ data: slugs });
    await docsClient.getPage(data.path)?.preload();
    return data;
  },
  head: ({ loaderData }) => {
    if (!loaderData) return {};
    const isIndex = loaderData.url === '/docs';

    const title = isIndex ? `${appName} Docs` : `${loaderData.title} | ${appName} Docs`;

    const head = seo({
        title,
        description: loaderData.description,
        path: `${loaderData.url}/`,
        image: absUrl(loaderData.imageUrl),
        imageAlt: `${loaderData.title}: ${appName} documentation`,
        // competitor names, for people searching for other tools
        keywords: loaderData.url === '/docs/alternatives' ? seoKeywords : undefined,
        type: 'article',
      });
    return {
      ...head,
      meta: noindexDocs.has(loaderData.url) ? [...head.meta, { name: 'robots', content: 'noindex' }] : head.meta,
      scripts: [jsonLdScript(breadcrumbJsonLd(loaderData))],
    };
  },
});

function Content({ path, url, title, description }: ReturnType<typeof Route.useLoaderData>) {
  const page = docsClient.getPage(path);
  if (!page) throw new Error(`unknown page: ${path}`);

  const { toc } = use(page.load());
  const MDX = page.body;
  const markdownUrl = `${basePath}${url}.md`;

  return (
    <DocsPage toc={toc}>
      <DocsTitle>{title}</DocsTitle>
      <DocsDescription>{description}</DocsDescription>
      <div className="-mt-4 flex flex-row items-center gap-2 border-b pb-6">
        <MarkdownCopyButton markdownUrl={markdownUrl} />
        <ViewOptionsPopover
          markdownUrl={markdownUrl}
          githubUrl={`${repoUrl}/blob/${gitConfig.branch}/docs/content/docs/${encodeURI(path)}`}
        />
      </div>
      <DocsBody>
        <MDX components={useMDXComponents()} />
      </DocsBody>
    </DocsPage>
  );
}

function Page() {
  return (
    <Suspense>
      <Content {...Route.useLoaderData()} />
    </Suspense>
  );
}
