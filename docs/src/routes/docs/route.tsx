import { createFileRoute, Outlet } from '@tanstack/react-router';
import { createServerFn } from '@tanstack/react-start';
import { staticFunctionMiddleware } from '@tanstack/start-static-server-functions';
import { useFumadocsLoader } from 'fumadocs-core/source/client';
import { DocsLayout } from 'fumadocs-ui/layouts/docs';
import { baseOptions } from '@/lib/layout.shared';
import { source } from '@/lib/source';

const loadPageTree = createServerFn({ method: 'GET' })
  .middleware([staticFunctionMiddleware])
  .handler(async () => ({
    pageTree: await source.serializePageTree(source.getPageTree()),
  }));

export const Route = createFileRoute('/docs')({
  component: Layout,
  loader: () => loadPageTree(),
  // identical for every docs page
  staleTime: Infinity,
});

function Layout() {
  const { pageTree } = useFumadocsLoader(Route.useLoaderData());

  return (
    <DocsLayout {...baseOptions()} tree={pageTree}>
      <Outlet />
    </DocsLayout>
  );
}
