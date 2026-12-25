export function resolveHubUrlFromApiBase(apiBaseUrl: string): string {
  return `${apiBaseUrl.replace(/\/api\/?$/, '')}/hubs/legalops`;
}
