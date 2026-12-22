import { appName, socials } from './shared';
import { absUrl } from './site';

interface SeoInput {
  title: string;
  description: string;
  /** Site path with trailing slash, e.g. /docs/install/ */
  path: string;
  /** Absolute image URL; defaults to the home card. */
  image?: string;
  imageAlt?: string;
  keywords?: string;
  type?: 'website' | 'article';
}

export const defaultOgImage = () => absUrl(`/og/home.png?v=${import.meta.env.VITE_OG_VERSION}`);

export function seo({
  title,
  description,
  path,
  image = defaultOgImage(),
  imageAlt = title,
  keywords,
  type = 'website',
}: SeoInput) {
  const url = absUrl(path);

  return {
    meta: [
      { title },
      { name: 'description', content: description },
      ...(keywords ? [{ name: 'keywords', content: keywords }] : []),
      { property: 'og:type', content: type },
      { property: 'og:site_name', content: appName },
      { property: 'og:locale', content: 'en_US' },
      { property: 'og:title', content: title },
      { property: 'og:description', content: description },
      { property: 'og:url', content: url },
      { property: 'og:image', content: image },
      { property: 'og:image:type', content: 'image/png' },
      { property: 'og:image:width', content: '1200' },
      { property: 'og:image:height', content: '630' },
      { property: 'og:image:alt', content: imageAlt },
      { name: 'twitter:card', content: 'summary_large_image' },
      { name: 'twitter:site', content: socials.x.handle },
      { name: 'twitter:creator', content: socials.x.handle },
      { name: 'twitter:title', content: title },
      { name: 'twitter:description', content: description },
      { name: 'twitter:image', content: image },
      { name: 'twitter:image:alt', content: imageAlt },
    ],
    links: [{ rel: 'canonical', href: url }],
  };
}

export const jsonLdScript = (data: object) => ({
  type: 'application/ld+json',
  children: JSON.stringify(data),
});

/** Borderless > Docs > Page, as a BreadcrumbList. */
export function breadcrumbJsonLd(page: { title: string; url: string }) {
  const crumbs = [
    { name: appName, url: absUrl('/') },
    { name: 'Docs', url: absUrl('/docs/') },
    ...(page.url === '/docs' ? [] : [{ name: page.title, url: absUrl(`${page.url}/`) }]),
  ];

  return {
    '@context': 'https://schema.org',
    '@type': 'BreadcrumbList',
    itemListElement: crumbs.map((c, i) => ({ '@type': 'ListItem', position: i + 1, name: c.name, item: c.url })),
  };
}
