import { render, screen, fireEvent, cleanup } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import GitHubActivity from './GitHubActivity';
import { calendar, type Activity } from './activityService';

const snapshot:Activity={
  username:'test',joined:'2023-12-31',today:'2024-03-01',start:'2024-02-28',end:'2024-03-01',
  synced:1,stale:false,stats:{total:2,thisYear:2,rolling:2,active:1,current:0,longest:1,best:null,missing:1,asOf:'2024-03-01'},
  days:[{date:'2024-02-28',count:0,level:0},{date:'2024-02-29',count:2,level:2}]
};
afterEach(()=>{cleanup();vi.unstubAllGlobals()});
test('leap days, Sunday weeks and gaps remain distinct from zero',()=>{
  const days=calendar(snapshot);
  expect(days.map(x=>x.row)).toEqual([5,6,7]);
  expect(days.map(x=>x.level)).toEqual([0,2,undefined]);
  expect(calendar({...snapshot,start:'2023-12-31',end:'2024-01-07'}).map(x=>x.column)).toEqual([2,2,2,2,2,2,2,3]);
});
test('keyboard details and independent historical queries',async()=>{
  const fetcher=vi.fn(async()=>Response.json(snapshot));
  vi.stubGlobal('fetch',fetcher);
  render(<QueryClientProvider client={new QueryClient()}><GitHubActivity title={null} description={null}/></QueryClientProvider>);
  expect(screen.getByText(/Loading activity/)).toBeTruthy();
  fireEvent.keyDown(await screen.findByRole('button',{name:/Data unavailable/}),{key:'ArrowUp'});
  expect(document.activeElement?.getAttribute('aria-label')).toContain('2024-02-29');
  fireEvent.change(screen.getByLabelText('Period'),{target:{value:'2023'}});
  await screen.findByLabelText('Period');
  expect(fetcher).toHaveBeenCalledWith(expect.stringContaining('?year=2023'),expect.anything());
  fireEvent.change(screen.getByLabelText('Period'),{target:{value:'rolling'}});
  await screen.findByLabelText('Period');
  expect(fetcher).toHaveBeenCalledWith(expect.stringContaining('?period=365days'),expect.anything());
});
