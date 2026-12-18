import { Link } from '@tanstack/react-router';
import { GitHubIcon, XIcon } from '@/components/icons';
import { appName, licenseUrl, releasesUrl, socials } from '@/lib/shared';

const linkClass =
  'rounded-sm underline-offset-4 hover:text-fd-foreground hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring';

export function Footer() {
  return (
    <footer className="mt-auto border-t border-fd-border">
      <div className="mx-auto flex w-full max-w-6xl flex-col gap-4 px-4 py-8 text-sm text-fd-muted-foreground md:flex-row md:items-center md:justify-between">
        <div className="flex flex-wrap items-center gap-x-6 gap-y-2">
          <span className="font-semibold text-fd-foreground">{appName}</span>
          <nav aria-label="Footer" className="flex flex-wrap gap-x-5 gap-y-2">
            <Link to="/docs/$/" params={{ _splat: '' }} className={linkClass}>
              Docs
            </Link>
            <a href={releasesUrl} target="_blank" rel="noreferrer" className={linkClass}>
              Releases
            </a>
            <Link to="/docs/$/" params={{ _splat: 'privacy' }} className={linkClass}>
              Privacy
            </Link>
          </nav>
        </div>

        <div className="flex flex-wrap items-center gap-x-5 gap-y-2">
          <a href={licenseUrl} target="_blank" rel="noreferrer" className={linkClass}>
            GPL-3.0 · {socials.github.handle}
          </a>
          <a
            href={socials.x.url}
            target="_blank"
            rel="noreferrer"
            aria-label={`X ${socials.x.handle}`}
            className={`${linkClass} inline-flex items-center`}
          >
            <XIcon className="size-4" />
          </a>
          <a
            href={socials.github.url}
            target="_blank"
            rel="noreferrer"
            aria-label={`GitHub ${socials.github.handle}`}
            className={`${linkClass} inline-flex items-center`}
          >
            <GitHubIcon className="size-4" />
          </a>
        </div>
      </div>
    </footer>
  );
}
