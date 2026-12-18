import { ArrowUpRightIcon, DownloadIcon, StarIcon } from 'lucide-react';
import { GitHubIcon } from '@/components/icons';
import type { ReactNode } from 'react';
import { cn } from '@/lib/cn';
import { formatBytes, type Release } from '@/lib/release';
import { appDescription, appTagline, latestReleaseUrl, repoUrl } from '@/lib/shared';

interface Props {
  release: Release | null;
  align: 'center' | 'start';
  title?: string;
  /** Buttons below the description. */
  children?: ReactNode;
}

/** Release pill, headline and description of the hero. */
export function HeroIntro({ release, align, title = appTagline, children }: Props) {
  const center = align === 'center';

  return (
    <div className={cn('flex flex-col', center ? 'items-center text-center' : 'items-start')}>
      {release ? (
        <a
          href={release.url}
          target="_blank"
          rel="noreferrer"
          className="mb-6 inline-flex max-w-full items-center gap-2 rounded-full border border-fd-primary/40 bg-fd-primary/10 px-3 py-1 text-xs font-medium text-fd-foreground transition-colors hover:bg-fd-primary/20 motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring"
        >
          <span className="shrink-0">{release.tag}</span>
          {release.highlight ? (
            <>
              <span aria-hidden className="text-fd-muted-foreground">·</span>
              <span className="truncate text-fd-muted-foreground">{release.highlight}</span>
            </>
          ) : null}
          <ArrowUpRightIcon aria-hidden className="size-3 shrink-0" />
        </a>
      ) : null}
      <h1 className={cn('text-4xl font-semibold tracking-tight text-balance sm:text-5xl lg:text-6xl', center ? 'max-w-3xl' : 'max-w-xl')}>
        {title}
      </h1>
      <p className={cn('mt-5 text-base text-fd-muted-foreground text-pretty sm:text-lg', center ? 'max-w-xl' : 'max-w-lg')}>
        {appDescription}
      </p>
      {children}
    </div>
  );
}

/** Download + star-on-GitHub buttons of the hero. */
export function HeroActions({ release, stars, align }: { release: Release | null; stars: number | null; align: 'center' | 'start' }) {
  const installer = release?.installer;

  return (
    <div className={cn('mt-8 flex flex-wrap items-center gap-3', align === 'center' && 'justify-center')}>
      <a
        href={installer?.url ?? latestReleaseUrl}
        className="inline-flex items-center gap-2 rounded-lg bg-fd-primary px-4 py-2.5 text-sm font-semibold text-fd-primary-foreground transition-colors hover:bg-fd-primary/90 motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring"
      >
        <DownloadIcon aria-hidden className="size-4" />
        Download
        {installer ? <span className="text-xs font-normal opacity-85">{formatBytes(installer.size)}</span> : null}
      </a>
      <a
        href={repoUrl}
        target="_blank"
        rel="noreferrer"
        className="group inline-flex items-center gap-2 rounded-lg border border-fd-border bg-fd-background px-4 py-2.5 text-sm font-semibold transition-colors hover:bg-fd-accent motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring"
      >
        <GitHubIcon aria-hidden className="size-4" />
        Star on GitHub
        {stars !== null ? (
          <span className="flex items-center gap-1 border-l border-fd-border pl-2 text-xs font-medium text-fd-muted-foreground">
            <StarIcon aria-hidden className="size-3.5 transition-colors group-hover:fill-amber-400 group-hover:text-amber-400 motion-reduce:transition-none" />
            {new Intl.NumberFormat('en', { notation: 'compact' }).format(stars)}
          </span>
        ) : null}
      </a>
    </div>
  );
}
