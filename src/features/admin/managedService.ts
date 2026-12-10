export type RecordValue = string | number | boolean | null;
export type CmsRecord = { id: string; [key: string]: RecordValue };
const base = import.meta.env.VITE_API_BASE_URL ?? '';
export async function managedList(kind: string): Promise<CmsRecord[]> {
  const response=await fetch(`${base}/api/admin/manage/${kind}`,{credentials:'same-origin'});if(!response.ok)throw new Error('Unable to load records.');return response.json() as Promise<CmsRecord[]>;
}
export async function managedWrite(kind:string,method:'POST'|'PUT'|'DELETE',record:CmsRecord):Promise<void> {
  const csrf=await fetch(`${base}/api/auth/csrf`,{credentials:'same-origin'});if(!csrf.ok)throw new Error('Session unavailable.');const token=await csrf.json() as {token:string};
  const response=await fetch(`${base}/api/admin/manage/${kind}${method==='POST'?'':`/${encodeURIComponent(record.id)}`}`,{method,credentials:'same-origin',headers:{'Content-Type':'application/json','X-CSRF-TOKEN':token.token},body:method==='DELETE'?undefined:JSON.stringify(record)});
  if(!response.ok){const body=await response.json().catch(()=>null) as {error?:string}|null;throw new Error(body?.error||'Unable to save. Check the values and try again.');}
}
