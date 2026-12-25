export function normalizarNomeTag(raw: string): string | null {
  const trimmed = (raw || '').trim();
  return trimmed.length >= 2 && trimmed.length <= 32 ? trimmed : null;
}
