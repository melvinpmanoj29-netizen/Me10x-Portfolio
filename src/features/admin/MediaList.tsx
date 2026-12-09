import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Award, FileText, Image as ImageIcon, MoreHorizontal, User } from 'lucide-react';
import { useState } from 'react';
import { deleteMedia, mediaItems, updateMediaStatus, type Media } from './adminService';

function formatLabel(mimeType: string) {
  if (mimeType === 'image/jpeg') return 'JPEG';
  if (mimeType === 'image/png') return 'PNG';
  if (mimeType === 'image/webp') return 'WEBP';
  if (mimeType === 'application/pdf') return 'PDF';
  return mimeType;
}

function MediaPreviewIcon({ item }: { item: Media }) {
  const lower = item.name.toLowerCase();
  if (item.mimeType === 'application/pdf') {
    if (lower.includes('cert')) return <Award size={28} aria-hidden="true" />;
    return <FileText size={28} aria-hidden="true" />;
  }
  if (lower.includes('portrait') || lower.includes('mypic') || lower.includes('profile')) {
    return <User size={28} aria-hidden="true" />;
  }
  return <ImageIcon size={28} aria-hidden="true" />;
}

export function MediaList() {
  const client = useQueryClient();
  const [openMenu, setOpenMenu] = useState<string | null>(null);
  const list = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-media'] }),
      client.invalidateQueries({ queryKey: ['admin-portrait'] }),
      client.invalidateQueries({ queryKey: ['admin-resume'] }),
    ]);
  };
  const update = useMutation({
    mutationFn: ({ id, status }: { id: string; status: string }) => updateMediaStatus(id, status),
    onSuccess: async () => { setOpenMenu(null); await refresh(); },
  });
  const remove = useMutation({
    mutationFn: (id: string) => deleteMedia(id),
    onSuccess: async () => { setOpenMenu(null); await refresh(); },
  });

  if (list.isPending) return <p role="status">Loading media…</p>;
  if (list.isError) return <p role="alert">Unable to load media.</p>;

  return (
    <>
      {list.data.length === 0 && <p className="muted">No media uploaded.</p>}
      <div className="cms-media-grid">
        {list.data.map((item) => {
          const isImage = item.mimeType.startsWith('image/');
          const menuOpen = openMenu === item.id;
          return (
            <article className="cms-media-card" key={item.id}>
              <div className="cms-media-card__preview">
                {isImage && item.status === 'published' ? (
                  <img
                    src={`${import.meta.env.VITE_API_BASE_URL ?? ''}/api/media/${encodeURIComponent(item.id)}`}
                    alt={item.altText || item.name}
                    loading="lazy"
                  />
                ) : (
                  <MediaPreviewIcon item={item} />
                )}
              </div>
              <div className="cms-media-card__footer">
                <div>
                  <p className="cms-media-card__name">{item.name}</p>
                  <div className="cms-media-card__meta">
                    <span>{formatLabel(item.mimeType)}</span>
                    <span className={item.status === 'published' ? 'cms-badge cms-badge--published' : 'cms-badge'}>
                      {item.status}
                    </span>
                  </div>
                </div>
                <button
                  type="button"
                  className="cms-kebab"
                  aria-label={`Actions for ${item.name}`}
                  aria-expanded={menuOpen}
                  onClick={() => setOpenMenu(menuOpen ? null : item.id)}
                >
                  <MoreHorizontal size={18} aria-hidden="true" />
                </button>
              </div>
              {menuOpen && (
                <div className="cms-menu" role="menu">
                  {item.status !== 'published' && (
                    <button
                      type="button"
                      role="menuitem"
                      disabled={update.isPending || remove.isPending}
                      onClick={() => { if (window.confirm('Publish this file for public access?')) update.mutate({ id: item.id, status: 'published' }); }}
                    >
                      Publish
                    </button>
                  )}
                  {item.status === 'published' && (
                    <button
                      type="button"
                      role="menuitem"
                      disabled={update.isPending || remove.isPending}
                      onClick={() => update.mutate({ id: item.id, status: 'draft' })}
                    >
                      Unpublish
                    </button>
                  )}
                  <button
                    type="button"
                    role="menuitem"
                    disabled={update.isPending || remove.isPending}
                    onClick={() => { if (window.confirm('Delete this media asset permanently?')) remove.mutate(item.id); }}
                  >
                    Delete
                  </button>
                </div>
              )}
            </article>
          );
        })}
      </div>
      {(update.isError || remove.isError) && <p role="alert">Unable to update media.</p>}
    </>
  );
}
