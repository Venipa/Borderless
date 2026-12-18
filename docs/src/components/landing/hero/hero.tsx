import type { Release } from '@/lib/release';
import { HeroActions, HeroIntro } from './intro';
import { Workflow } from './workflow';

export function Hero({ release, stars }: { release: Release | null; stars: number | null }) {
  return (
    <section className="relative isolate overflow-hidden px-4 pb-10 pt-16 lg:pt-24">
      <div aria-hidden className="pointer-events-none absolute left-1/2 top-0 -z-10 h-[30rem] w-[60rem] max-w-full -translate-x-1/2 rounded-full bg-[radial-gradient(closest-side,rgba(218,52,119,0.22),transparent)]" />
      <HeroIntro release={release} align="center">
        <HeroActions release={release} stars={stars} align="center" />
      </HeroIntro>
      <div className="mt-12">
        <Workflow />
      </div>
    </section>
  );
}
