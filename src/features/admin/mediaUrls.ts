export const previewUrl = (id: string) => `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/admin/media/${encodeURIComponent(id)}/preview`;
