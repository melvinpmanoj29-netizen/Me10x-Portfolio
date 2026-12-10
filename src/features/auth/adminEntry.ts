let expiresAt = 0;
export function allowAdminEntry() { expiresAt = Date.now() + 5 * 60_000; }
export function hasAdminEntry() { return Date.now() < expiresAt; }
export function clearAdminEntry() { expiresAt = 0; }
