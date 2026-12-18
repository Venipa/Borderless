import { ArrowUpRightIcon, ChevronDownIcon, ChevronRightIcon, DownloadIcon, PackageIcon } from 'lucide-react';
import { Popover, PopoverContent, PopoverTrigger } from 'fumadocs-ui/components/ui/popover';
import { cn } from '@/lib/cn';
import { formatBytes, formatReleaseDate, type DownloadAsset, type Release } from '@/lib/release';
import { releasesUrl } from '@/lib/shared';
import { ReleaseNotes } from './release-notes';

const focus = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring';

function ExternalLink({ href, label }: { href: string; label: string }) {
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      className={cn('inline-flex items-center gap-1.5 rounded-sm text-sm font-medium text-fd-primary hover:underline', focus)}
    >
      {label}
      <ArrowUpRightIcon aria-hidden className="size-3.5" />
    </a>
  );
}

function MenuItem({ label, asset }: { label: string; asset: DownloadAsset | null }) {
  if (!asset) return null;

  return (
    <a
      href={asset.url}
      className="flex items-center gap-3 rounded-md px-3 py-2 text-sm transition-colors hover:bg-fd-accent motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-fd-ring"
    >
      <PackageIcon aria-hidden className="size-4 text-fd-primary" />
      <span className="flex-1 font-medium">{label}</span>
      <span className="text-xs text-fd-muted-foreground">{formatBytes(asset.size)}</span>
    </a>
  );
}

function TimelineItem({ release, latest }: { release: Release; latest: boolean }) {
  return (
    <li className="relative pb-8 pl-6 last:pb-0">
      <span
        aria-hidden
        className={cn('absolute -left-[5px] top-1.5 size-2.5 rounded-full border-2 border-fd-background', latest ? 'bg-fd-primary' : 'bg-fd-muted-foreground/60')}
      />
      <div className="flex flex-wrap items-baseline gap-x-3">
        <span className="font-semibold">{release.tag}</span>
        <time dateTime={release.publishedAt} className="text-xs text-fd-muted-foreground">
          {formatReleaseDate(release.publishedAt)}
        </time>
      </div>
      {release.notes[0] ? <p className="mt-1 text-sm text-fd-muted-foreground text-pretty">{release.notes[0]}</p> : null}

      <div className="mt-2 flex flex-wrap items-center gap-x-5 gap-y-1">
        <ExternalLink href={release.url} label="On GitHub" />
      </div>

      {release.body ? (
        <details open={latest} className="release-details group mt-3 rounded-xl border border-fd-border bg-fd-card">
          <summary
            className={cn(
              'flex cursor-pointer list-none items-center gap-2 rounded-xl px-4 py-2.5 text-sm font-medium marker:hidden [&::-webkit-details-marker]:hidden',
              focus,
            )}
          >
            <ChevronRightIcon aria-hidden className="size-4 text-fd-muted-foreground transition-transform duration-200 group-open:rotate-90 motion-reduce:transition-none" />
            Release notes
          </summary>
          <div className="border-t border-fd-border px-4 py-4">
            <ReleaseNotes tree={release.body} />
          </div>
        </details>
      ) : null}
    </li>
  );
}

function Timeline({ releases }: { releases: Release[] }) {
  if (releases.length === 0) return null;

  return (
    <div className="mx-auto mt-14 max-w-2xl text-left">
      <h3 className="text-sm font-semibold uppercase tracking-wider text-fd-muted-foreground">Recent releases</h3>
      <ol className="mt-5 border-l border-fd-border">
        {releases.map((release, index) => (
          <TimelineItem key={release.tag} release={release} latest={index === 0} />
        ))}
      </ol>
    </div>
  );
}

function Unavailable() {
  return (
    <div className="mx-auto mt-8 max-w-md rounded-2xl border border-fd-border bg-fd-card p-6 text-center">
      <p className="font-medium">Release info is unavailable right now.</p>
      <p className="mt-1 text-sm text-fd-muted-foreground">GitHub Releases has the newest installer, portable zip and MSIX.</p>
      <div className="mt-4">
        <ExternalLink href={releasesUrl} label="Open GitHub Releases" />
      </div>
    </div>
  );
}

export function Download({ release, recent }: { release: Release | null; recent: Release[] }) {
  return (
    <section id="download" aria-labelledby="download-title" className="mx-auto w-full max-w-6xl scroll-mt-24 px-4 py-16 text-center lg:py-24">
      <h2 id="download-title" className="text-3xl font-semibold tracking-tight sm:text-4xl">Get Borderless</h2>
      {release ? (
        <>
          <p className="mt-3 text-sm text-fd-muted-foreground">
            {release.tag} · {formatReleaseDate(release.publishedAt)} · Windows 10/11
          </p>
          <div className="mt-8 flex justify-center">
            <div className="inline-flex rounded-lg bg-fd-primary text-fd-primary-foreground shadow-lg shadow-fd-primary/20">
              {release.installer ? (
                <a
                  href={release.installer.url}
                  className={cn('inline-flex items-center justify-center gap-2 rounded-l-lg px-6 py-3 text-base font-semibold transition-colors hover:bg-white/10 motion-reduce:transition-none', focus)}
                >
                  <DownloadIcon aria-hidden className="size-5" />
                  Download for Windows
                  <span className="text-xs font-normal opacity-85">{formatBytes(release.installer.size)}</span>
                </a>
              ) : null}
              <Popover>
                <PopoverTrigger
                  aria-label="More download options"
                  className={cn('grid w-11 place-items-center rounded-r-lg border-l border-white/25 transition-colors hover:bg-white/10 motion-reduce:transition-none', focus)}
                >
                  <ChevronDownIcon aria-hidden className="size-4" />
                </PopoverTrigger>
                <PopoverContent align="end" sideOffset={8} className="w-60 p-1.5">
                  <MenuItem label="Portable zip" asset={release.portable} />
                  <MenuItem label="MSIX package" asset={release.msix} />
                  <a
                    href={releasesUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-1 block border-t border-fd-border px-3 pb-1 pt-2.5 text-xs text-fd-muted-foreground hover:text-fd-foreground"
                  >
                    All releases and older versions
                  </a>
                </PopoverContent>
              </Popover>
            </div>
          </div>
          <p className="mt-3 text-xs text-fd-muted-foreground">Installer recommended. Free and open source, GPL-3.0.</p>
          <Timeline releases={recent} />
        </>
      ) : (
        <Unavailable />
      )}
    </section>
  );
}
