import { createFileRoute } from '@tanstack/react-router';
import { Faq } from '@/components/landing/faq';
import { Download } from '@/components/landing/download';
import { Features } from '@/components/landing/features';
import { Hero } from '@/components/landing/hero/hero';
import { Footer } from '@/components/footer';
import { SiteHeader } from '@/components/site-header';
import { getRecentReleases, getStars } from '@/lib/landing-data';
import { getLatestRelease, type Release } from '@/lib/release';
import { faqJsonLd } from '@/lib/faq';
import { defaultOgImage, jsonLdScript, seo } from '@/lib/seo';
import { appName, latestReleaseUrl, ogHomeAlt, repoUrl, seoDescription, seoKeywords, seoTitle, socials } from '@/lib/shared';
import { absUrl, siteUrl } from '@/lib/site';

function softwareJsonLd(release: Release | null) {
  return {
    '@context': 'https://schema.org',
    '@type': 'SoftwareApplication',
    name: appName,
    alternateName: ['Borderless Windowed', 'Borderless for Windows'],
    description: seoDescription,
    url: siteUrl,
    image: defaultOgImage(),
    screenshot: ['/app-screenshot-1.png', '/app-screenshot-2.png'].map(absUrl),
    operatingSystem: 'Windows',
    applicationCategory: 'UtilitiesApplication',
    isAccessibleForFree: true,
    keywords: seoKeywords,
    featureList: [
      'Borderless window',
      'Always on top',
      'Expand to screen',
      'Custom position and size',
      'Cursor lock',
      'Hide cursor',
      'Remove game menus',
      'Resolution, refresh rate and monitor per game',
      'Game volume in front and in the background',
      'Lower other apps while a game is in front',
      'Global hotkeys',
      'Process priority and power plan per game',
      'Rule import and export',
      'Per-game rules by exe or window title: exact, starts with, contains or regex',
      'Installed games from Steam, Xbox, EA, Epic, GOG and Ubisoft',
      'Profiles that rules follow, switchable from the tray or a hotkey',
    ],
    author: { '@type': 'Person', name: socials.github.handle, url: socials.github.url },
    license: 'https://www.gnu.org/licenses/gpl-3.0.html',
    downloadUrl: release?.installer?.url ?? latestReleaseUrl,
    ...(release ? { softwareVersion: release.tag.replace(/^v/, '') } : {}),
    offers: { '@type': 'Offer', price: '0', priceCurrency: 'USD' },
  };
}

export const Route = createFileRoute('/')({
  loader: async () => {
    const [release, recent, stars] = await Promise.all([getLatestRelease(), getRecentReleases(), getStars()]);
    return { release, recent, stars };
  },
  head: ({ loaderData }) => ({
    ...seo({ title: seoTitle, description: seoDescription, path: '/', keywords: seoKeywords, imageAlt: ogHomeAlt }),
    scripts: [
      jsonLdScript(softwareJsonLd(loaderData?.release ?? null)),
      jsonLdScript({ '@context': 'https://schema.org', '@type': 'WebSite', name: appName, url: absUrl('/') }),
      jsonLdScript(faqJsonLd()),
    ],
  }),
  component: Home,
});

function Home() {
  const { release, recent, stars } = Route.useLoaderData();

  return (
    <>
      <SiteHeader release={release} stars={stars} />
      <main className="flex-1">
        <Hero release={release} stars={stars} />
        <Features />
        <Faq />
        <Download release={release} recent={recent} />
      </main>
      <Footer />
    </>
  );
}
