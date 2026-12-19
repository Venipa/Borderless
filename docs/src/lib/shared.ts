import { createGetUrl } from 'fumadocs-core/source';

export const appName = 'Borderless';
export const docsRoute = '/docs';
export const docsImageRoute = '/og/docs';

export const brandColor = '#DA3477';

export const appTagline = 'Keep games and apps borderless';
export const appDescription =
  'Match by title and executable, then re-apply window styles while Borderless runs in the background.';

// Search text for the landing page; the visible H1 stays appTagline.
export const seoTitle = 'Borderless: Free Borderless Windowed Tool for Windows Games';
export const seoDescription =
  'Force borderless windowed fullscreen on any game or app. Per-game rules by window title or exe, always on top, cursor lock and background volume. Free and open source.';
export const seoKeywords = [
  'borderless windowed',
  'borderless fullscreen',
  'fullscreen windowed',
  'force borderless',
  'windowed fullscreen',
  'borderless gaming',
  'Borderless Gaming alternative',
  'Windowed Borderless Gaming alternative',
  'WindowTop alternative',
  'DxWnd alternative',
  'Fullscreenizer alternative',
  'SRWE alternative',
  'Special K borderless',
  'Magpie',
  'Lossless Scaling alternative',
].join(', ');
export const ogHomeAlt =
  'Borderless: borderless windowed for any game, next to the app rule editor for ELDEN RING with borderless window, monitor and resolution, cursor and performance options';

/** Developer notes that should stay out of search results and the sitemap. */
export const noindexDocs = new Set(['/docs/awaui-reference']);

export const docsDescription =
  'Documentation for Borderless: keep Windows games and apps in borderless layouts.';

export const gitConfig = {
  user: 'Venipa',
  repo: 'Borderless',
  branch: 'master',
};

export const repoUrl = `https://github.com/${gitConfig.user}/${gitConfig.repo}`;
export const releasesUrl = `${repoUrl}/releases`;
export const latestReleaseUrl = `${releasesUrl}/latest`;
export const licenseUrl = `${repoUrl}/blob/${gitConfig.branch}/LICENSE`;

export const socials = {
  x: { handle: '@Venipa', url: 'https://x.com/Venipa' },
  github: { handle: 'Venipa', url: 'https://github.com/Venipa' },
} as const;

const getImageUrl = createGetUrl(docsImageRoute);

export function getPageImageUrl(page: { slugs: string[]; locale?: string }) {
  const segments = [...page.slugs, 'image.png'];
  return { segments, url: getImageUrl(segments, page.locale) };
}
