import { expect, test, type Page } from '@playwright/test';
import { fastForward, openGame, sendCommand } from './support/game';
import { DEBUG_TAG } from './support/target';

const SHOTS = process.env.PROGRESS_SHOTS;

/** Opens a status bar window from its button, or from the game menu when the bar has no room. */
async function openWindow(page: Page, name: string): Promise<void> {
  // The bar moves its window buttons into the menu once the fonts load and it measures itself.
  await page.getByRole('button', { name: 'Finanzas' }).waitFor();
  await page.waitForTimeout(1_500);
  const button = page.getByRole('button', { name, exact: true });
  if (await button.isVisible()) {
    await button.click();
    return;
  }
  await page.getByRole('button', { name: 'Menú' }).click();
  await page.getByRole('menuitem', { name }).click();
}

async function shot(page: Page, name: string): Promise<void> {
  if (SHOTS !== undefined) await page.screenshot({ path: `${SHOTS}/${name}.png` });
}

test('every player gets the pause, the speeds and the skip-ahead button', async ({ page }) => {
  await openGame(page);
  const speeds = page.getByRole('group', { name: 'Velocidad' });
  await expect(speeds.getByRole('button', { name: 'Pausa' })).toBeVisible();
  const fast = speeds.getByRole('button', { name: '20x' });
  await fast.click();
  await expect(fast).toHaveAttribute('aria-pressed', 'true');
  await speeds.getByRole('button', { name: '1x' }).click();

  await page.getByRole('button', { name: 'Avanzar hasta...' }).click();
  await expect(page.getByRole('menuitem')).toHaveCount(3);
  await shot(page, 'skip-menu');
  await page.getByRole('menuitem', { name: 'Mañana a las 7:00' }).click();
  await expect(page.getByRole('button', { name: 'Dejar de avanzar' })).toBeVisible();
  await expect(fast).toHaveAttribute('aria-pressed', 'true');
  await page.getByRole('button', { name: 'Dejar de avanzar' }).click();
  await expect(speeds.getByRole('button', { name: '1x' })).toHaveAttribute('aria-pressed', 'true');
});

test('the game menu offers the automatic pause choices', async ({ page }) => {
  await openGame(page);
  await page.getByRole('button', { name: 'Menú' }).click();
  await page.getByText('Pausa automática').click();
  await expect(page.getByRole('checkbox', { name: 'Amenaza de bomba' })).toBeChecked();
  await expect(page.getByRole('checkbox', { name: 'Incendio' })).toBeChecked();
  await expect(page.getByRole('checkbox', { name: 'Llega el VIP' })).toBeChecked();
  await shot(page, 'auto-pause');
});

test('the stars window lists the next star checklist, reputation and milestones', async ({
  page,
}) => {
  await openGame(page);
  await page.getByRole('button', { name: 'Rango actual: 1 estrella' }).click();
  await expect(page.getByText('Población 0 de 300')).toBeVisible();
  await expect(page.getByText('Reputación')).toBeVisible();
  await expect(page.getByText('Hitos')).toBeVisible();
  await expect(page.getByText(/^Oficinas: 0 de 10/)).toBeVisible();
  await shot(page, 'stars-window');
});

test('the finance window lends and takes back money', async ({ page }) => {
  await openGame(page);
  await page.getByRole('button', { name: 'Finanzas' }).click();
  await page.getByRole('tab', { name: 'Préstamo' }).click();
  await expect(page.getByText('Préstamo del banco')).toBeVisible();
  await expect(page.getByText('Deuda: $0 de $1.000.000')).toBeVisible();
  await page.getByRole('button', { name: 'Pedir $500.000' }).click();
  await expect(page.getByText('Deuda: $500.000 de $1.000.000')).toBeVisible();
  await shot(page, 'finance-loan');
  await page.getByRole('button', { name: 'Devolver $500.000' }).click();
  await expect(page.getByText('Deuda: $0 de $1.000.000')).toBeVisible();
});

test(`the city offers contracts in the Objetivos window after a day ${DEBUG_TAG}`, async ({
  page,
}) => {
  await openGame(page);
  await openWindow(page, 'Objetivos');
  await expect(page.getByText('Contratos de la ciudad')).toBeVisible();
  await expect(page.getByText(/No hay contratos abiertos/)).toBeVisible();
  await sendCommand(page, { type: 'buildLobby', level: 1, x0: 100, x1: 160, height: 1 });
  await fastForward(page, 8_640);
  await expect(page.locator('.goals-window__contract')).toHaveCount(3, { timeout: 15_000 });
  await expect(page.getByText('Premios del mes')).toBeVisible();
  await expect(page.getByText('Pedidos de la gente')).toBeVisible();
  await expect(page.getByText('Visitas', { exact: true })).toBeVisible();
  await shot(page, 'goals-window');
});
