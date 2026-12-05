import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    passWithNoTests: true,
    projects: [
      'apps/*',
      'tools/*',
      {
        test: {
          name: 'repo',
          testTimeout: 30_000,
          include: ['scripts/**/*.test.ts'],
        },
      },
    ],
  },
});
