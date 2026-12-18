import { createServerFn } from '@tanstack/react-start';
import { staticFunctionMiddleware } from '@tanstack/start-static-server-functions';
import { githubJson, toRelease, type ApiRelease, type Release } from './release';

/** The three newest releases, for the download timeline. */
export const getRecentReleases = createServerFn({ method: 'GET' })
  .middleware([staticFunctionMiddleware])
  .handler(async (): Promise<Release[]> => {
    const data = await githubJson<ApiRelease[]>('/releases?per_page=3');
    return data ? data.slice(0, 3).map(toRelease) : [];
  });

/** Stargazer count for the header; null hides it. */
export const getStars = createServerFn({ method: 'GET' })
  .middleware([staticFunctionMiddleware])
  .handler(async (): Promise<number | null> => {
    const data = await githubJson<{ stargazers_count?: number }>('');
    return typeof data?.stargazers_count === 'number' ? data.stargazers_count : null;
  });
