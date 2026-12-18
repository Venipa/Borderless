import type { Root } from 'hast';
import { toJsxRuntime } from 'hast-util-to-jsx-runtime';
import type { ComponentProps } from 'react';
import type { NoteTree } from '@/lib/release-notes';
import { Fragment, jsx, jsxs } from 'react/jsx-runtime';

function NoteLink({ node: _node, ...props }: ComponentProps<'a'> & { node?: unknown }) {
  return <a {...props} target="_blank" rel="noreferrer" />;
}

// Each release title is an h3, so headings inside the notes render as h4 to keep the outline in order.
const noteHeadings = { h1: 'h4', h2: 'h4', h3: 'h4', h4: 'h4', h5: 'h4', h6: 'h4' } as const;

/** Release body with the docs prose styling. The tree is already sanitized at build time. */
export function ReleaseNotes({ tree }: { tree: NoteTree }) {
  return (
    <div className="prose text-start">
      {toJsxRuntime(tree as unknown as Root, { Fragment, jsx, jsxs, components: { a: NoteLink, ...noteHeadings } })}
    </div>
  );
}
