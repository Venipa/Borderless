import { createRootRoute, HeadContent, Outlet, Scripts } from '@tanstack/react-router';
import { RootProvider } from 'fumadocs-ui/provider/tanstack';
import SearchDialog from '@/components/search';
import { appName, brandColor, ogHomeAlt, seoDescription, seoTitle } from '@/lib/shared';
import { assetUrl } from '@/lib/site';
import { seo } from '@/lib/seo';
import appCss from '@/styles/app.css?url';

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
        <RootProvider search={{ SearchDialog }} theme={{ defaultTheme: 'dark' }}>
          <Outlet />
        </RootProvider>
        <Scripts />
      </body>
    </html>
  );
}
