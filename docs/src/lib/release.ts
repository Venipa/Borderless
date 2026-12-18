import { createServerFn } from '@tanstack/react-start';
import { staticFunctionMiddleware } from '@tanstack/start-static-server-functions';
import { renderReleaseBody, type NoteTree } from './release-notes';
import { gitConfig } from './shared';

export interface DownloadAsset {
  name: string;
  url: string;
  size: number;
}

export interface Release {
  tag: string;
  name: string;
  url: string;
  publishedAt: string;
  notes: string[];
  /** Full release body as a hast tree; SourceForge links removed. */
  body: NoteTree | null;
  /** Short phrase for the hero pill. */
  highlight: string | null;
  installer: DownloadAsset | null;
  portable: DownloadAsset | null;
  msix: DownloadAsset | null;
}

interface ApiAsset {
  name: string;
  browser_download_url: string;
  size: number;
}

export interface ApiRelease {
  tag_name: string;
  name: string | null;
  html_url: string;
  published_at: string;
  body: string | null;
  assets: ApiAsset[];
}

const toAsset = (asset: ApiAsset | undefined): DownloadAsset | null =>
  asset ? { name: asset.name, url: asset.browser_download_url, size: asset.size } : null;

// The *-bundled.zip is the same file kept for old in-app updaters; it is not offered.
export function pickAssets(assets: ApiAsset[]) {
  const find = (test: (name: string) => boolean) => assets.find((a) => test(a.name.toLowerCase()));

  return {
    installer: toAsset(find((n) => n.endsWith('-setup.exe'))),
    portable: toAsset(find((n) => n.endsWith('.zip') && !n.includes('bundled'))),
    msix: toAsset(find((n) => n.endsWith('.msix'))),
  };
}

const SKIPPED_PREFIX = /^(chore|docs|ci|test|tests|style|refactor|build)(\([^)]*\))?!?:/i;

/** Turns the commit list of a release body into short user-facing lines. */
export function getReleaseNotes(body: string | null, maxItems = 5): string[] {
  if (!body) return [];

  const lines = body
    .replace(/```[\s\S]*?```/g, '')
    .replace(/\r\n/g, '\n')
    .split('\n')
    .map((line) => line.trim())
    // badge/image lines such as the SourceForge download button
    .filter((line) => !line.startsWith('[![') && !line.startsWith('!['))
    .map((line) =>
      line
        .replace(/^#+\s*/, '')
        .replace(/^[-*+]\s+/, '')
        .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
        .replace(/\s*\([0-9a-f]{7,40}\)\s*$/, '')
        .replace(/[*_`~]/g, '')
        .trim(),
    )
    .filter((line) => line.length > 0 && !/^changes$/i.test(line));

  const userFacing = lines.filter((line) => !SKIPPED_PREFIX.test(line));
  return (userFacing.length > 0 ? userFacing : lines)
    .slice(0, maxItems)
    .map((line) => line.replace(/^\w+(\([^)]*\))?!?:\s*/, ''))
    .map((line) => line.charAt(0).toUpperCase() + line.slice(1));
}

/** First clause of the first note, short enough for a pill. */
export function getHighlight(notes: string[]): string | null {
  const first = notes[0]?.split(',')[0]?.trim();
  if (!first) return null;
  return first.length > 48 ? `${first.slice(0, 47).trimEnd()}…` : first;
}

export function toRelease(data: ApiRelease): Release {
  const notes = getReleaseNotes(data.body);

  return {
    tag: data.tag_name,
    name: data.name ?? data.tag_name,
    url: data.html_url,
    publishedAt: data.published_at,
    notes,
    body: renderReleaseBody(data.body),
    highlight: getHighlight(notes),
    ...pickAssets(data.assets),
  };
}

/** GET against the repo API; null on any failure so callers can fall back. */
export async function githubJson<T>(path: string): Promise<T | null> {
  const token = process.env.GITHUB_TOKEN;

  try {
    const response = await fetch(`https://api.github.com/repos/${gitConfig.user}/${gitConfig.repo}${path}`, {
      headers: {
        Accept: 'application/vnd.github+json',
        'User-Agent': 'Borderless-Docs',
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
    });
    return response.ok ? ((await response.json()) as T) : null;
  } catch {
    return null;
  }
}

async function fetchRelease(): Promise<Release | null> {
  const data = await githubJson<ApiRelease>('/releases/latest');
  return data ? toRelease(data) : null;
}

/** Runs at build time; the static middleware stores the result as a JSON file for client navigation. */
export const getLatestRelease = createServerFn({ method: 'GET' })
  .middleware([staticFunctionMiddleware])
  .handler(fetchRelease);

export function formatBytes(bytes: number): string {
  const mb = bytes / (1024 * 1024);
  return mb >= 1 ? `${mb.toFixed(mb >= 10 ? 0 : 1)} MB` : `${Math.round(bytes / 1024)} KB`;
}

export function formatReleaseDate(iso: string): string {
  return new Intl.DateTimeFormat('en', {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(iso));
}
