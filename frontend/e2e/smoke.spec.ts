import { test, expect } from '@playwright/test';

test.describe('LexFerreira LegalOps v4.0 — Fluxos Críticos E2E', () => {
  test('1. Dossiê carrega sem erros de console e alterna Modo Papel/Escuro', async ({ page }) => {
    const consoleErrors: string[] = [];
    page.on('console', (msg) => {
      if (msg.type() === 'error') consoleErrors.push(msg.text());
    });

    await page.goto('/');
    await expect(page.getByText('LegalOps v4.0')).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Consulta de Processos' })).toBeVisible();

    await page.getByRole('button', { name: 'Modo Papel' }).click();
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'paper');
    await expect(page.getByRole('button', { name: 'Escuro' })).toBeVisible();

    await page.getByRole('button', { name: 'Escuro' }).click();
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');

    expect(consoleErrors).toEqual([]);
  });

  test('2. Prazos (Kanban) renderiza isolado sem Search Hero nem Dossiê', async ({ page }) => {
    await page.goto('/');
    await page.getByRole('button', { name: /Prazos/ }).first().click();

    await expect(page.getByText(/Quadro Kanban/i)).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Consulta de Processos' })).toHaveCount(0);
  });

  test('3. Base & IA carrega chunks lazy (Gerador de Peças e TesesPanel)', async ({ page }) => {
    await page.goto('/');
    await page.getByRole('button', { name: /Base & IA/ }).first().click();

    await expect(page.getByText(/Gerador de Peças/i)).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Consulta de Processos' })).toHaveCount(0);
  });

  test('4. Rota de Login (/login) abre corretamente', async ({ page }) => {
    await page.goto('/login');
    await expect(page.locator('input[type="password"]')).toBeVisible();
  });
});
