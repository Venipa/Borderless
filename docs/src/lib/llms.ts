import { basePath } from './site';
import { docsLlms } from './source';

/** Serves a generated agent file (llms.txt, page .md) for a request under the base path. */
export async function serveLlms(request: Request): Promise<Response> {
  // prerender requests files with a trailing slash
  const path = new URL(request.url).pathname.slice(basePath.length).replace(/(.)\/+$/, '$1') || '/';
  return (await docsLlms.serve(path)) ?? new Response(null, { status: 404 });
}
