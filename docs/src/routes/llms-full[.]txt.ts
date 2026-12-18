import { createFileRoute } from '@tanstack/react-router';
import { serveLlms } from '@/lib/llms';

export const Route = createFileRoute('/llms-full.txt')({
  server: {
    handlers: {
      GET: ({ request }) => serveLlms(request),
    },
  },
});
