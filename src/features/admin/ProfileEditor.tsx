import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { profileSettings, saveProfile, type ContentStatus, type ProfileSettings } from './adminService';

export function ProfileEditor() {
  const query = useQuery({ queryKey: ['admin-profile'], queryFn: profileSettings, retry: false });
  if (query.isPending) return <p role="status">Loading profile…</p>;
  if (query.isError) return <p role="alert">Unable to load profile.</p>;
  return <ProfileForm initial={query.data} />;
}

function ProfileForm({ initial }: { initial: ProfileSettings }) {
  const [value, setValue] = useState(initial);
  const client = useQueryClient();
  const save = useMutation({
    mutationFn: saveProfile,
    onSuccess: async () => {
      await Promise.all([
        client.invalidateQueries({ queryKey: ['admin-profile'] }),
        client.invalidateQueries({ queryKey: ['home'] }),
      ]);
    },
  });

  return (
    <form className="contact-form" onSubmit={(event) => { event.preventDefault(); save.mutate(value); }}>
      <label>Full name<input value={value.fullName} maxLength={200} required onChange={(e) => setValue({ ...value, fullName: e.target.value })} /></label>
      <label>Brand name<input value={value.brandName} maxLength={100} required onChange={(e) => setValue({ ...value, brandName: e.target.value })} /></label>
      <label>Headline<input value={value.headline ?? ''} maxLength={300} onChange={(e) => setValue({ ...value, headline: e.target.value })} /></label>
      <label>Tagline<input value={value.tagline ?? ''} maxLength={300} onChange={(e) => setValue({ ...value, tagline: e.target.value })} /></label>
      <label>Bio<textarea value={value.bio ?? ''} maxLength={10000} onChange={(e) => setValue({ ...value, bio: e.target.value })} /></label>
      <label>Availability<input value={value.availability ?? ''} maxLength={200} onChange={(e) => setValue({ ...value, availability: e.target.value })} /></label>
      <label>Publication<select value={value.status} onChange={(e) => setValue({ ...value, status: e.target.value as ContentStatus })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
      <button className="button button--primary" disabled={save.isPending}>Save profile</button>
      {save.isSuccess && <p role="status">Profile saved.</p>}
      {save.isError && <p role="alert">Unable to save profile.</p>}
    </form>
  );
}
