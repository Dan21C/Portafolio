import type { ComponentType } from 'react';
import { BarChart3, Boxes, Building2, CalendarClock, CalendarDays, Contact, FileUp, Folder, Image, LayoutDashboard, MapPin, Settings, Tag, Users } from 'lucide-react';

/**
 * Única fuente de verdad del menú y del acceso por rol en el admin.
 * El menú, el guard de rutas y el breadcrumb leen de aquí. El API aplica su propia
 * autorización por permisos (AdminPermissions.ForRoles); esta tabla debe coincidir con ella.
 */
export type Role = 'Admin' | 'Comercial' | 'Editor' | 'Viewer';
export type NavGroupId = 'inicio' | 'comercial' | 'prospeccion' | 'sitio' | 'administracion';
export type NavItem = {
  id: string;
  label: string;
  /** null = módulo aún no disponible (se muestra deshabilitado). */
  path: string | null;
  icon: ComponentType;
  group: NavGroupId;
  /** 'any' = cualquier sesión válida (el Dashboard es el destino del guard: nunca puede bloquearse). */
  roles: readonly Role[] | 'any';
  /** Coincidencia exacta para el resaltado (p. ej. /leads no debe activarse en /leads/importar). */
  end?: boolean;
};

const SALES: readonly Role[] = ['Admin', 'Comercial'];
const CONTENT: readonly Role[] = ['Admin', 'Editor', 'Viewer'];
const ADMIN: readonly Role[] = ['Admin'];

export const navGroups: readonly { id: NavGroupId; label: string }[] = [
  { id: 'inicio', label: 'Inicio' },
  { id: 'comercial', label: 'Comercial' },
  { id: 'prospeccion', label: 'Prospección' },
  { id: 'sitio', label: 'Sitio web' },
  { id: 'administracion', label: 'Administración' },
];

export const navItems: readonly NavItem[] = [
  { id: 'dashboard', label: 'Dashboard', path: '/dashboard', icon: LayoutDashboard, group: 'inicio', roles: 'any' },
  { id: 'pendientes', label: 'Mis pendientes', path: '/pendientes', icon: CalendarClock, group: 'inicio', roles: SALES },
  { id: 'solicitudes', label: 'Solicitudes', path: '/solicitudes', icon: BarChart3, group: 'comercial', roles: SALES },
  { id: 'leads', label: 'Leads', path: '/leads', icon: Contact, group: 'comercial', roles: SALES, end: true },
  { id: 'empresas', label: 'Empresas', path: '/empresas', icon: Building2, group: 'comercial', roles: SALES },
  { id: 'eventos', label: 'Eventos', path: '/eventos', icon: CalendarDays, group: 'prospeccion', roles: SALES },
  { id: 'sedes', label: 'Sedes', path: '/sedes', icon: MapPin, group: 'prospeccion', roles: SALES },
  { id: 'importar', label: 'Importar leads', path: '/leads/importar', icon: FileUp, group: 'prospeccion', roles: SALES },
  { id: 'soluciones', label: 'Soluciones', path: '/soluciones', icon: Boxes, group: 'sitio', roles: CONTENT },
  { id: 'categorias', label: 'Categorías', path: '/categorias', icon: Folder, group: 'sitio', roles: CONTENT },
  { id: 'etiquetas', label: 'Etiquetas', path: null, icon: Tag, group: 'sitio', roles: CONTENT },
  { id: 'medios', label: 'Medios', path: null, icon: Image, group: 'sitio', roles: CONTENT },
  { id: 'usuarios', label: 'Usuarios', path: '/usuarios', icon: Users, group: 'administracion', roles: ADMIN },
  { id: 'configuracion', label: 'Configuración', path: null, icon: Settings, group: 'administracion', roles: ADMIN },
];

const norm = (role: string) => role.toLocaleLowerCase();
export const canAccess = (roles: readonly string[], item: NavItem) => item.roles === 'any' || item.roles.some((allowed) => roles.some((role) => norm(role) === norm(allowed)));

/** Módulo dueño de una ruta: el ítem con el prefijo más largo (/leads/importar gana sobre /leads). */
export function itemForPath(pathname: string): NavItem | undefined {
  let best: NavItem | undefined;
  for (const item of navItems) {
    if (!item.path) continue;
    if ((pathname === item.path || pathname.startsWith(`${item.path}/`)) && (!best || item.path.length > best.path!.length)) best = item;
  }
  return best;
}

/** Rutas sin dueño en el menú (404, etc.) no se bloquean aquí. */
export const canAccessPath = (roles: readonly string[], pathname: string) => { const item = itemForPath(pathname); return !item || canAccess(roles, item); };

export type VisibleGroup = { id: NavGroupId; label: string; items: NavItem[] };
export const visibleNav = (roles: readonly string[]): VisibleGroup[] =>
  navGroups.map((group) => ({ ...group, items: navItems.filter((item) => item.group === group.id && canAccess(roles, item)) })).filter((group) => group.items.length > 0);

export const groupLabel = (id: NavGroupId) => navGroups.find((group) => group.id === id)!.label;

export function breadcrumb(pathname: string): string[] {
  const item = itemForPath(pathname);
  return item ? ['APX', 'Admin', groupLabel(item.group)] : ['APX', 'Admin'];
}

// ---------- Estado abierto/cerrado de los grupos, por usuario ----------
const storageKey = (userId: string | undefined) => `apx.admin.nav.collapsed.${userId ?? 'anon'}`;
export function readCollapsed(userId: string | undefined): NavGroupId[] {
  try { const value = JSON.parse(localStorage.getItem(storageKey(userId)) ?? '[]'); return Array.isArray(value) ? value.filter((x) => typeof x === 'string') as NavGroupId[] : []; } catch { return []; }
}
export function writeCollapsed(userId: string | undefined, groups: NavGroupId[]) {
  try { localStorage.setItem(storageKey(userId), JSON.stringify(groups)); } catch { /* almacenamiento no disponible: el estado vive solo en memoria */ }
}

/** Decisión del guard de rutas (AdminProtectedRoute): pura para poder probarla. */
export type RouteDecision = { kind: 'loading' } | { kind: 'login' } | { kind: 'allow' } | { kind: 'redirect'; to: '/dashboard'; denied: string };
export function routeDecision(status: string, roles: readonly string[], pathname: string): RouteDecision {
  if (status === 'loading') return { kind: 'loading' };
  if (status !== 'authenticated') return { kind: 'login' };
  const item = itemForPath(pathname);
  return !item || canAccess(roles, item) ? { kind: 'allow' } : { kind: 'redirect', to: '/dashboard', denied: item.label };
}
