import { apiRequest } from '../../shared/api/client';

export function validImage(file: Blob) {
  return ['image/jpeg', 'image/png'].includes(file.type) && file.size > 0 && file.size <= 2 * 1024 * 1024;
}

export async function uploadImage(id: number, file: File) {
  if (!validImage(file)) throw new RangeError('image');
  const body = new FormData();
  body.append('file', file);
  const result = await apiRequest<unknown>(`/products/${id}/image`, { method: 'POST', body });
  if (!result || typeof result !== 'object' || !('imageUrl' in result)
    || typeof result.imageUrl !== 'string' || !result.imageUrl.trim()) throw new Error('imageUrl');
  return result.imageUrl;
}
