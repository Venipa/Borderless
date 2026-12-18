import { createRouter, lazyRouteComponent } from '@tanstack/react-router';
import { routeTree } from './routeTree.gen';
import { basePath } from '@/lib/site';

export function getRouter() {
  return createRouter({
    routeTree,
    basepath: basePath || '/',
    trailingSlash: 'always',
    defaultPreload: 'intent',
    scrollRestoration: true,
    defaultNotFoundComponent: lazyRouteComponent(() => import('@/components/not-found'), 'NotFound'),
    defaultErrorComponent: lazyRouteComponent(() => import('@/components/route-error'), 'RouteError'),
  });
}

declare module '@tanstack/react-router' {
  interface Register {
    router: ReturnType<typeof getRouter>;
  }
}
