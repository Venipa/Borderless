import type { Root as HastRoot } from 'hast';
import type { List, Root as MdastRoot, PhrasingContent, RootContent } from 'mdast';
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

const COMMIT_TYPE = /^(feat|fix|chore|docs|perf|test|ci|build|refactor|style|revert)(?:\([^)]*\))?!?:\s+/;
const COMMIT_HASH = /\s*\(([0-9a-f]{7,10})\)/;

type CommitGroup = 'New' | 'Fixed' | 'Other';

/** Takes "fix: " off a commit line, marks its hash as small print and returns the group it belongs to. */
function cleanCommitLine(content: PhrasingContent[]): CommitGroup {
  const first = content[0];
  if (first?.type !== 'text') return 'Other';

  const type = COMMIT_TYPE.exec(first.value)?.[1];
  const text = first.value.replace(COMMIT_TYPE, '');
  first.value = text.charAt(0).toUpperCase() + text.slice(1);

  const at = content.findIndex((node) => node.type === 'text' && COMMIT_HASH.test(node.value));
  const node = content[at];
  const match = node?.type === 'text' ? COMMIT_HASH.exec(node.value) : null;
  if (node?.type === 'text' && match) {
    content.splice(
      at,
      1,
      { type: 'text', value: `${node.value.slice(0, match.index)} ` },
      { type: 'emphasis', data: { hName: 'small' }, children: [{ type: 'text', value: match[1] ?? '' }] },
      { type: 'text', value: node.value.slice(match.index + match[0].length) },
    );
  }
  return type === 'feat' ? 'New' : type === 'fix' ? 'Fixed' : 'Other';
}

/** Splits the commit list the release workflow writes under "Changes" into New, Fixed and Other. */
function groupCommits(tree: MdastRoot) {
  const at = tree.children.findIndex((node) => node.type === 'heading' && textOf(node) === 'Changes');
  const heading = tree.children[at];
  const list = tree.children[at + 1];
  if (heading?.type !== 'heading' || list?.type !== 'list' || !list.children.some((item) => COMMIT_TYPE.test(textOf(item)))) return;

  const groups: Record<CommitGroup, List['children']> = { New: [], Fixed: [], Other: [] };
  for (const item of list.children) {
    const line = item.children[0];
    groups[line?.type === 'paragraph' ? cleanCommitLine(line.children) : 'Other'].push(item);
  }
  tree.children.splice(
    at,
    2,
    ...Object.entries(groups)
      .filter(([, items]) => items.length > 0)
      .flatMap(([title, items]): RootContent[] => [
        { ...heading, children: [{ type: 'text', value: title }] },
        { ...list, children: items },
      ]),
  );
}

/** Headings in a release body sit below the page's own section headings. */
const HEADING_SHIFT = 3;

const processor = unified()
  .use(remarkParse)
  .use(remarkGfm)
  .use(() => cleanTree)
  .use(() => groupCommits)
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
