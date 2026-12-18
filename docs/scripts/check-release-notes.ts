import assert from 'node:assert/strict';
import type { Root } from 'hast';
import { toJsxRuntime } from 'hast-util-to-jsx-runtime';
import { renderToStaticMarkup } from 'react-dom/server';
import { Fragment, jsx, jsxs } from 'react/jsx-runtime';
import { renderReleaseBody } from '../src/lib/release-notes';

const sample = [
  '## Changes',
  '',
  '[![Download](https://a.fsdn.com/button.svg)](https://sourceforge.net/projects/borderless/files/latest/download)',
  '',
  '- Rule editor with **history** navigation ([abc1234](https://github.com/Venipa/Borderless/commit/abc1234))',
  '- Mirror: [downloads](https://downloads.sourceforge.net/borderless/x.zip) and [project](https://sourceforge.net/p/borderless)',
  '- Plain https://sourceforge.net/projects/borderless/ link',
  '- [bad](javascript:alert(1)) and <script>alert(1)</script>',
  '',
  '```',
  'code',
  '```',
].join('\n');

const tree = renderReleaseBody(sample);
assert.ok(tree);
const html = renderToStaticMarkup(toJsxRuntime(tree as unknown as Root, { Fragment, jsx, jsxs }));

assert.ok(!/sourceforge|fsdn/i.test(html), 'no SourceForge host survives: ' + html);
assert.ok(!/<img/.test(html), 'badge image removed');
assert.ok(!/<script|javascript:/i.test(html), 'no script or javascript: url');
assert.ok(html.includes('<h5>Changes</h5>'), 'headings are shifted down');
assert.ok(html.includes('<strong>history</strong>'), 'markdown still rendered');
assert.ok(html.includes('href="https://github.com/Venipa/Borderless/commit/abc1234"'), 'normal links kept');
assert.ok(html.includes('downloads') && html.includes('project'), 'link text kept');
assert.ok(html.includes('<pre><code>code'), 'code block kept');
assert.equal((html.match(/<p>\s*<\/p>/g) ?? []).length, 0, 'no empty paragraphs');
assert.equal(renderReleaseBody('[![b](https://img.shields.io/x.svg)](https://sourceforge.net/x)'), null, 'badge-only body is empty');

console.log('release-notes: ok');
