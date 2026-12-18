import type { Root as HastRoot } from 'hast';
import type { Root as MdastRoot, RootContent } from 'mdast';
import remarkGfm from 'remark-gfm';
import remarkParse from 'remark-parse';
import remarkRehype from 'remark-rehype';
import { unified } from 'unified';
import { visit } from 'unist-util-visit';

const SAFE_PROTOCOLS = new Set(['http:', 'https:', 'mailto:']);

function parseUrl(url: string): URL | null {
  try {
    return new URL(url, 'https://example.invalid');
  } catch {
    return null;
  }
}

export function isSourceForge(url: string): boolean {
  const host = parseUrl(url)?.hostname.toLowerCase() ?? '';
  return host === 'sourceforge.net' || host.endsWith('.sourceforge.net');
}

const isUnsafe = (url: string) => {
  const parsed = parseUrl(url);
  return !parsed || (url.includes(':') && !SAFE_PROTOCOLS.has(parsed.protocol));
};

const textOf = (node: RootContent): string =>
  'value' in node ? String(node.value) : 'children' in node ? node.children.map(textOf).join('') : '';

const hasImage = (node: RootContent): boolean =>
  node.type === 'image' || node.type === 'imageReference' || ('children' in node && node.children.some(hasImage));

const isEmpty = (node: RootContent): boolean =>
  node.type === 'text' ? node.value.trim() === '' : 'children' in node && node.children.every(isEmpty);

/** Drops SourceForge links and badges, unsafe URLs, and anything left empty. Mutates the tree. */
function cleanTree(tree: MdastRoot) {
  const definitions = new Map<string, string>();
  visit(tree, 'definition', (node) => {
    definitions.set(node.identifier, node.url);
  });
  const urlOf = (node: { url?: string; identifier?: string }) => node.url ?? definitions.get(node.identifier ?? '') ?? '';

  visit(tree, (node, index, parent) => {
    if (!parent || index === undefined) return;

    if (node.type === 'definition' && isSourceForge(node.url)) {
      parent.children.splice(index, 1);
      return index;
    }
    if (node.type === 'image' || node.type === 'imageReference') {
      if (isSourceForge(urlOf(node))) {
        parent.children.splice(index, 1);
        return index;
      }
    }
    if (node.type === 'link' || node.type === 'linkReference') {
      const url = urlOf(node);
      const bare = textOf(node).trim() === url;
      if (isSourceForge(url) && (bare || hasImage(node))) {
        parent.children.splice(index, 1);
        return index;
      }
      if (isSourceForge(url) || (node.type === 'link' && isUnsafe(url))) {
        parent.children.splice(index, 1, ...node.children);
        return index;
      }
    }
  });

  // Badge-only lines leave empty paragraphs, list items and headings behind.
  let changed = true;
  while (changed) {
    changed = false;
    visit(tree, (node, index, parent) => {
      if (!parent || index === undefined) return;
      if (['paragraph', 'listItem', 'heading', 'blockquote'].includes(node.type) && isEmpty(node as RootContent)) {
        parent.children.splice(index, 1);
        changed = true;
        return index;
      }
    });
  }
}

/** Headings in a release body sit below the page's own section headings. */
const HEADING_SHIFT = 3;

const processor = unified()
  .use(remarkParse)
  .use(remarkGfm)
  .use(() => cleanTree)
  // Raw HTML is dropped (allowDangerousHtml stays off), so nothing in a release body can inject markup.
  .use(remarkRehype);

/** Plain-data shape of the hast tree, so it can cross the server function boundary. */
export interface NoteNode {
  type: string;
  tagName?: string;
  value?: string;
  properties?: Record<string, string | number | boolean | string[] | undefined>;
  children?: NoteNode[];
}

export interface NoteTree {
  type: 'root';
  children: NoteNode[];
}

/** GitHub-flavoured release body as a hast tree, rendered to React on the page. */
export function renderReleaseBody(body: string | null): NoteTree | null {
  if (!body?.trim()) return null;

  const tree = processor.runSync(processor.parse(body.replace(/\r\n/g, '\n'))) as HastRoot;
  visit(tree, 'element', (node) => {
    delete node.position;
    const level = /^h([1-6])$/.exec(node.tagName)?.[1];
    if (level) node.tagName = `h${Math.min(6, Number(level) + HEADING_SHIFT)}`;
  });
  visit(tree, 'text', (node) => {
    delete node.position;
  });
  delete tree.position;

  return tree.children.length > 0 ? (tree as unknown as NoteTree) : null;
}
