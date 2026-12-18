import { Link } from '@tanstack/react-router';
import { ChevronRightIcon } from 'lucide-react';
import { faqs } from '@/lib/faq';

const focus = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring';

export function Faq() {
  return (
    <section aria-labelledby="faq-title" className="mx-auto w-full max-w-3xl px-4 py-14 lg:py-20">
      <h2 id="faq-title" className="text-3xl font-semibold tracking-tight text-balance">
        Questions
      </h2>
      <div className="mt-8 flex flex-col gap-3">
        {faqs.map(({ q, a, link }) => {
          const [before, after] = link ? a.split(link.text) : [a, ''];

          return (
            <details key={q} className="group rounded-xl border border-fd-border bg-fd-card">
              <summary
                className={`flex cursor-pointer list-none items-center gap-3 rounded-xl px-4 py-3 font-medium marker:hidden [&::-webkit-details-marker]:hidden ${focus}`}
              >
                <ChevronRightIcon
                  aria-hidden
                  className="size-4 shrink-0 text-fd-muted-foreground transition-transform duration-200 group-open:rotate-90 motion-reduce:transition-none"
                />
                {q}
              </summary>
              <p className="border-t border-fd-border px-4 py-4 text-sm text-fd-muted-foreground text-pretty">
                {before}
                {link ? (
                  <Link to="/docs/$/" params={{ _splat: link.to }} className="font-medium text-fd-primary hover:underline">
                    {link.text}
                  </Link>
                ) : null}
                {after}
              </p>
            </details>
          );
        })}
      </div>
    </section>
  );
}
