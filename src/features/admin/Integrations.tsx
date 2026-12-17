import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { managedList, managedWrite, type CmsRecord, type RecordValue } from './managedService';

function timestamp(value:RecordValue) {
  return value ? new Date(Number(value)*1000).toLocaleString() : 'Never';
}

export function MailStatus({row}:{row:CmsRecord}) {
  const client=useQueryClient();
  const retry=useMutation({
    mutationFn:(kind:string)=>managedWrite('integrations/retry/'+row.id+'/'+kind,'POST',{id:row.id}),
    onSettled:()=>client.invalidateQueries({queryKey:['managed','enquiries']})
  });
  return <div style={{overflowWrap:'anywhere'}}>
    <strong>ME10X-{row.id.replaceAll('-','')}</strong>
    {['visitor','owner'].map(kind=><p key={kind}>
      {kind==='visitor'?'Acknowledgement':'Owner notification'} · {row[kind+'_state'] || 'Not queued'}<br/>
      Last attempt · {timestamp(row[kind+'_attempt'])}
      {row[kind+'_failure'] && <strong> · {row[kind+'_failure']}</strong>}
      {row[kind+'_state']==='Failed' && <button type="button" disabled={retry.isPending} onClick={()=>retry.mutate(kind)}>Retry {kind} email</button>}
    </p>)}
    <small>Accepted means the provider accepted the request. Delivery is unconfirmed.</small>
    {retry.error && <p role="alert">{retry.error.message}</p>}
  </div>;
}

export function Integrations() {
  const client=useQueryClient();
  const query=useQuery({queryKey:['managed','integrations'],queryFn:()=>managedList('integrations')});
  const update=useMutation({
    mutationFn:(record:CmsRecord|null)=>managedWrite(record?'integrations':'integrations/sync','POST',record??{id:''}),
    onSettled:()=>client.invalidateQueries()
  });
  const row=query.data?.[0];
  if (!row) return <p role="status">{query.isError?'Settings unavailable.':'Loading settings…'}</p>;
  const now=Date.now()/1000;
  return <section className="cms-card managed-editor">
    <h2>GitHub &amp; notifications</h2>
    <form className="contact-form managed-form" onSubmit={e=>{
      e.preventDefault();
      const data=new FormData(e.currentTarget);
      update.mutate({id:'1',username:String(data.get('username')),heading:String(data.get('heading')),
        summary:String(data.get('summary')),display_order:Number(data.get('order')),visible:data.has('visible'),
        visitor:data.has('visitor'),owner_mail:data.has('owner')});
    }}>
      <label>GitHub username<input required maxLength={39} name="username" defaultValue={String(row.username)}/></label>
      <label>Section heading<input required maxLength={200} name="heading" defaultValue={String(row.heading)}/></label>
      <label>Description<textarea name="summary" maxLength={500} defaultValue={String(row.summary)}/></label>
      <label>Display order<input type="number" required name="order" defaultValue={Number(row.display_order)}/></label>
      <label><input type="checkbox" name="visible" defaultChecked={!!row.visible}/>Show GitHub activity</label>
      <h3>Enquiry emails</h3>
      <p>{row.mailReady?'Email provider configured.':'Email paused. Check server configuration.'}</p>
      <label><input type="checkbox" name="visitor" defaultChecked={!!row.visitor}/>Visitor acknowledgement {!row.visitorAllowed && '(disabled on server)'}</label>
      <label><input type="checkbox" name="owner" defaultChecked={!!row.owner_mail}/>Owner notification {!row.ownerAllowed && '(disabled on server)'}</label>
      <button className="button button--primary" disabled={update.isPending}>Save settings</button>
    </form>
    <h3>GitHub sync · @{row.username}</h3>
    <p>Last success · {timestamp(row.synced)}</p>
    <p>{Number(row.sync_until)>now?'Syncing…':!row.synced?'Awaiting import':Number(row.reconcile_after)>now?'Historical pass complete':'Next historical year · '+row.next_year}</p>
    {row.failure && <p role="alert">{row.failure}</p>}
    {!row.githubReady && <p>Manual sync requires the backend GitHub token.</p>}
    <button className="button button--secondary" disabled={!row.githubReady||update.isPending} onClick={()=>update.mutate(null)}>Sync saved account</button>
    {update.error && <p role="alert">{update.error.message}</p>}
    {update.isSuccess && <p role="status">{update.variables?'Settings saved.':'Activity updated.'}</p>}
  </section>;
}
