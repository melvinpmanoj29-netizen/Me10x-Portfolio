import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { adminProjects, gallery, mediaItems, removeGalleryItem, saveGalleryItem } from './adminService';

export function GalleryEditor() {
  const [project, setProject] = useState(''); const [image, setImage] = useState(''); const [order, setOrder] = useState(0); const client = useQueryClient();
  const projects = useQuery({ queryKey: ['admin-projects'], queryFn: adminProjects, retry: false });
  const media = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  const items = useQuery({ queryKey: ['admin-gallery', project], queryFn: () => gallery(project), enabled: Boolean(project), retry: false });
  const refresh = async () => { await Promise.all([client.invalidateQueries({ queryKey: ['admin-gallery', project] }), client.invalidateQueries({ queryKey: ['project-relations'] })]); };
  const save = useMutation({ mutationFn: () => saveGalleryItem(project, image, order), onSuccess: refresh });
  const remove = useMutation({ mutationFn: (mediaId: string) => removeGalleryItem(project, mediaId), onSuccess: refresh });
  if (projects.isPending || media.isPending) return <p role="status">Loading gallery settings…</p>;
  if (projects.isError || media.isError) return <p role="alert">Unable to load gallery settings.</p>;
  const images = media.data.filter((item) => item.status === 'published' && ['image/jpeg', 'image/png', 'image/webp'].includes(item.mimeType) && item.altText?.trim());
  return <div className="contact-form"><p>Publish an image with descriptive alt text in Media before adding it to a gallery.</p><label>Project<select value={project} onChange={(event) => { setProject(event.target.value); setImage(''); }}><option value="">Select a project</option>{projects.data.map((item) => <option key={item.id} value={item.id}>{item.title} ({item.status})</option>)}</select></label>{project && <><label>Published image<select value={image} onChange={(event) => setImage(event.target.value)}><option value="">Select an image</option>{images.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label><label>Display order<input type="number" min="0" max="10000" value={order} onChange={(event) => setOrder(Number(event.target.value))} /></label><button type="button" disabled={!image || save.isPending} onClick={() => save.mutate()}>Add or reorder image</button>{items.isPending && <p role="status">Loading gallery…</p>}{items.isError && <p role="alert">Unable to load this gallery.</p>}<ul>{items.data?.map((item) => <li key={item.mediaId}>{item.name} — {item.status}, order {item.displayOrder} <button type="button" disabled={remove.isPending} onClick={() => { if (window.confirm('Remove this image from the gallery? The media file will remain in your library.')) remove.mutate(item.mediaId); }}>Remove</button></li>)}</ul></>}{(save.isError || remove.isError) && <p role="alert">Unable to update the gallery.</p>}</div>;
}
