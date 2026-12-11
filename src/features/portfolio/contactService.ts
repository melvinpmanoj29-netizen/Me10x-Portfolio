export interface ContactInfo { heading:string; description:string|null; email:string|null; phone:string|null; whatsapp:string|null; location:string|null; availability:string|null }
export interface SocialLink { id:string; platform:string; label:string; url:string; show_footer:boolean }
async function read<T>(path:string):Promise<T> {const response=await fetch(`${import.meta.env.VITE_API_BASE_URL??''}${path}`);if(!response.ok)throw new Error('Content unavailable');return response.json() as Promise<T>;}
export async function contactInfo(){return read<ContactInfo[]>('/api/content/contact');}
export async function socialLinks(){return read<SocialLink[]>('/api/content/social');}
export async function contactChallenge(){return read<{local:boolean;token?:string}>('/api/contact/challenge');}
export function socialIconUrl(platform: string, url: string) {
  return `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/social/icon?theme=monochrome-v2&platform=${encodeURIComponent(platform)}&url=${encodeURIComponent(url)}`;
}
