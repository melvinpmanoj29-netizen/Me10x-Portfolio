import { fireEvent, render, screen, cleanup, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import { Integrations, MailStatus } from './Integrations';
import { managedWrite } from './managedService';

vi.mock('./managedService',()=>({
  managedList:vi.fn().mockResolvedValue([{id:1,username:'test',heading:'Activity',summary:'',display_order:25,
    visitor:true,owner_mail:true,visible:false,githubReady:true}]),
  managedWrite:vi.fn().mockResolvedValue(undefined)
}));
afterEach(()=>{cleanup();vi.clearAllMocks()});

test('only failed jobs offer a retry',async()=>{
  render(<QueryClientProvider client={new QueryClient()}>
    <MailStatus row={{id:'abc',owner_state:'Failed',visitor_state:'Accepted',owner_failure:'Provider HTTP 400'}}/>
  </QueryClientProvider>);
  expect(screen.queryByText('Retry visitor email')).toBeNull();
  fireEvent.click(screen.getByText('Retry owner email'));
  await waitFor(()=>expect(managedWrite).toHaveBeenCalledWith('integrations/retry/abc/owner','POST',{id:'abc'}));
});
test('admin can change section visibility and request a sync',async()=>{
  render(<QueryClientProvider client={new QueryClient()}><Integrations/></QueryClientProvider>);
  fireEvent.click(await screen.findByLabelText('Show GitHub activity'));
  fireEvent.click(screen.getByText('Save settings'));
  await screen.findByText('Settings saved.');
  expect(managedWrite).toHaveBeenCalledWith('integrations','POST',expect.objectContaining({visible:true,username:'test'}));
  fireEvent.click(screen.getByText('Sync saved account'));
  await screen.findByText('Activity updated.');
});
