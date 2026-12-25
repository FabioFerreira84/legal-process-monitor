import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    include: ['src/app/**/*.spec.ts'],
    exclude: ['src/app/utils/calculadora-prazo.spec.ts']
  }
});
