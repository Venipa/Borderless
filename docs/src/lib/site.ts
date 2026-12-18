// The fallbacks only matter while vite.config.ts loads the source module, before env is injected.
/** Public site URL without trailing slash, e.g. https://venipa.github.io/Borderless */
export const siteUrl = (import.meta.env.VITE_SITE_URL ?? '').replace(/\/+$/, '');

/** Vite base without trailing slash ('' when served from the domain root). */
export const basePath = (import.meta.env.BASE_URL ?? '/').replace(/\/+$/, '');

/** Absolute URL for a site path such as /docs/install/. */
export function absUrl(path: string): string {
  return `${siteUrl}${path.startsWith('/') ? path : `/${path}`}`;
}

/** Base-aware URL for a file in public/. */
export function assetUrl(path: string): string {
  return `${basePath}${path.startsWith('/') ? path : `/${path}`}`;
}
