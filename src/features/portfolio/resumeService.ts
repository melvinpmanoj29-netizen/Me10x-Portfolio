export async function resumeAvailability(): Promise<boolean> {
  const response = await fetch(`${import.meta.env.VITE_API_BASE_URL ?? ''}/api/resume/availability`);
  if (!response.ok) throw new Error('Résumé availability could not be checked.');
  const data: unknown = await response.json();
  return typeof data === 'object' && data !== null && 'available' in data && data.available === true;
}
export const resumeDownloadUrl = `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/resume/download`;
