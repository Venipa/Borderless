import { Link } from '@tanstack/react-router';
import { StarIcon } from 'lucide-react';
import { FullSearchTrigger, SearchTrigger } from 'fumadocs-ui/layouts/shared/slots/search-trigger';
import { ThemeSwitch } from 'fumadocs-ui/layouts/shared/slots/theme-switch';
import { GitHubIcon } from '@/components/icons';
import { Logo } from '@/components/logo';
import { cn } from '@/lib/cn';
import type { Release } from '@/lib/release';
import { appName, releasesUrl, repoUrl } from '@/lib/shared';

const focus = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring';
const navLink = `rounded-md px-2.5 py-1.5 text-sm text-fd-muted-foreground transition-colors hover:text-fd-foreground motion-reduce:transition-none ${focus}`;

function NavLinks() {
  return (
    <>
      <Link to="/docs/$/" params={{ _splat: '' }} className={navLink}>Docs</Link>
      <a href={releasesUrl} target="_blank" rel="noreferrer" className={navLink}>Releases</a>
    </>
  );
}

/** Slim bar with a version chip and live star count. */
export function SiteHeader({ release, stars }: { release: Release | null; stars: number | null }) {
  return (
    <header className="sticky top-0 z-40 border-b border-fd-border bg-fd-background/80 backdrop-blur-lg">
      <nav aria-label="Main" className="mx-auto flex h-14 w-full max-w-6xl items-center gap-2 px-4">
        <Link to="/" className={cn('mr-2 rounded-md', focus)} aria-label={appName}>
          <Logo />
        </Link>
        {release ? (
          <a
            href={release.url}
            target="_blank"
            rel="noreferrer"
            className={cn('rounded-full border border-fd-primary/40 bg-fd-primary/10 px-2.5 py-0.5 text-xs font-medium transition-colors hover:bg-fd-primary/20 motion-reduce:transition-none', focus)}
          >
            {release.tag}
          </a>
        ) : null}
        <div className="ml-2 hidden items-center sm:flex">
          <NavLinks />
        </div>
        <div className="ml-auto flex items-center gap-2">
          <FullSearchTrigger className="hidden w-48 lg:flex" />
          <SearchTrigger aria-label="Search" className="lg:hidden" />
          <ThemeSwitch className="hidden sm:inline-flex" />
          <a
            href={repoUrl}
            target="_blank"
            rel="noreferrer"
            className={cn('inline-flex items-center gap-2 rounded-lg border border-fd-border px-3 py-1.5 text-sm font-medium transition-colors hover:bg-fd-accent motion-reduce:transition-none', focus)}
          >
            <GitHubIcon className="size-4" />
            <span className="hidden sm:inline">GitHub</span>
            {stars !== null ? (
              <span className="inline-flex items-center gap-1 border-l border-fd-border pl-2 text-fd-muted-foreground">
                <StarIcon aria-hidden className="size-3.5" />
                {new Intl.NumberFormat('en', { notation: 'compact' }).format(stars)}
              </span>
            ) : null}
          </a>
        </div>
      </nav>
    </header>
  );
}
