import { createFileRoute } from '@tanstack/react-router';
import { serveLlms } from '@/lib/llms';

export const Route = createFileRoute('/docs/{$}.md')({
  server: {
    handlers: {
      GET: ({ request }) => serveLlms(request),
    },
  },
});
