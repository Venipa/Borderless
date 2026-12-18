import { createRootRoute, HeadContent, Outlet, Scripts } from '@tanstack/react-router';
import { RootProvider } from 'fumadocs-ui/provider/tanstack';
import { lazy, useState } from 'react';
import type { SharedProps } from 'fumadocs-ui/contexts/search';
import { appName, brandColor, ogHomeAlt, seoDescription, seoTitle } from '@/lib/shared';
import { assetUrl } from '@/lib/site';
import { seo } from '@/lib/seo';
import appCss from '@/styles/app.css?url';

const rybbitSiteId = import.meta.env.VITE_RYBBIT_SITE_ID;

const SearchDialog = lazy(() => import('@/components/search'));

// Mounted on first open, so the search index and dialog stay out of the first load.
function LazySearchDialog(props: SharedProps) {
  const [opened, setOpened] = useState(props.open);
  if (props.open && !opened) setOpened(true);
  return opened ? <SearchDialog {...props} /> : null;
}

const home = seo({
  title: seoTitle,
  description: seoDescription,
  path: '/',
  imageAlt: ogHomeAlt,
});

export const Route = createRootRoute({
  head: () => ({
    meta: [
      { charSet: 'utf-8' },
      { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      { name: 'theme-color', content: brandColor },
      { name: 'application-name', content: appName },
      ...home.meta,
    ],
    links: [
      { rel: 'stylesheet', href: appCss },
      { rel: 'icon', href: assetUrl('/favicon.ico'), sizes: '48x48' },
      { rel: 'icon', href: assetUrl('/icon.png'), type: 'image/png' },
      { rel: 'apple-touch-icon', href: assetUrl('/apple-touch-icon.png') },
    ],
    // Root head renders once; the script follows client-side navigation itself.
    scripts: rybbitSiteId
      ? [{ src: `https://rybbit.venipa.net/api/script.js?siteId=${rybbitSiteId}`, defer: true }]
      : [],
  }),
  component: RootComponent,
});

function RootComponent() {
  return (
    <html lang="en" suppressHydrationWarning>
      <head>
        <HeadContent />
      </head>
      <body className="flex min-h-screen flex-col">
        <RootProvider search={{ SearchDialog: LazySearchDialog }} theme={{ defaultTheme: 'dark' }}>
          <Outlet />
        </RootProvider>
        <Scripts />
      </body>
    </html>
  );
}
