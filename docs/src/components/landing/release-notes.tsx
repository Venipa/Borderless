import type { Root } from 'hast';
import { toJsxRuntime } from 'hast-util-to-jsx-runtime';
import type { ComponentProps } from 'react';
import type { NoteTree } from '@/lib/release-notes';
import { Fragment, jsx, jsxs } from 'react/jsx-runtime';

function NoteLink({ node: _node, ...props }: ComponentProps<'a'> & { node?: unknown }) {
  return <a {...props} target="_blank" rel="noreferrer" />;
}

/** Release body with the docs prose styling. The tree is already sanitized at build time. */
export function ReleaseNotes({ tree }: { tree: NoteTree }) {
  return (
    <div className="prose text-start">
      {toJsxRuntime(tree as unknown as Root, { Fragment, jsx, jsxs, components: { a: NoteLink } })}
    </div>
  );
}
