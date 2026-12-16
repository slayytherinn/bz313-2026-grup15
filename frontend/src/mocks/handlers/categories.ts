import { http, HttpResponse } from 'msw';
import { categories, staff } from '../data';
import { ErrorCodes, StaffRole } from '../../shared/contract';
import type { ProblemDetails } from '../../shared/api/problem';
import { isValidCategory, type Category, type CategoryInput } from '../../features/categories/categoryApi';

const records: Category[] = [...categories];

export function resetCategories() {
  records.splice(0, records.length, ...categories);
}

export function listCategories() {
  return [...records].sort((a, b) => a.sortOrder - b.sortOrder);
}

function problem(status: number, title: string, code?: string) {
  return HttpResponse.json({ status, title, code } satisfies ProblemDetails, { status });
}

function checkManager(request: Request) {
  const token = request.headers.get('Authorization');
  const user = staff.find((s) => token === `Bearer mock-token-${s.id}`);
  if (!user && token !== 'Bearer mock-table-token-7') {
    return problem(401, 'Giriş yapılmamış.');
  }
  if (user?.role !== StaffRole.Manager) {
    return problem(403, 'Bu işlem için yetkiniz yok.', ErrorCodes.ForbiddenRole);
  }
}

async function readInput(request: Request): Promise<CategoryInput | null> {
  const body = await request.json().catch(() => null) as CategoryInput | null;
  if (!body?.name || typeof body.name.tr !== 'string') return null;
  const { tr, en, zh } = body.name;
  if ([en, zh].some((value) => value !== undefined && typeof value !== 'string')) return null;
  if (!isValidCategory(body)) return null;
  return { name: { tr, en, zh }, sortOrder: body.sortOrder };
}

const invalid = () => problem(400, 'Kategori bilgileri geçersiz.', ErrorCodes.ValidationFailed);

export const categoryHandlers = [
  http.get('/api/categories', ({ request }) =>
    checkManager(request) ?? HttpResponse.json(listCategories())
  ),

  http.post('/api/categories', async ({ request }) => {
    const denied = checkManager(request);
    if (denied) return denied;

    const body = await readInput(request);
    if (!body) return invalid();

    const id = Math.max(0, ...records.map((c) => c.id)) + 1;
    const category = { id, ...body };
    records.push(category);
    return HttpResponse.json(category, { status: 201 });
  }),

  http.put('/api/categories/:id', async ({ request, params }) => {
    const denied = checkManager(request);
    if (denied) return denied;

    const body = await readInput(request);
    if (!body) return invalid();

    const id = Number(params.id);
    const index = records.findIndex((c) => c.id === id);
    if (index === -1) return problem(404, 'Kategori bulunamadı.', ErrorCodes.NotFound);

    records[index] = { id, ...body };
    return HttpResponse.json(records[index]);
  }),
];
