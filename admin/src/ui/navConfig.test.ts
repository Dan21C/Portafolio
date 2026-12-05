import { describe, expect, it } from 'vitest';
import { breadcrumb, canAccessPath, itemForPath, navItems, readCollapsed, routeDecision, visibleNav, writeCollapsed } from './navConfig';

const menu = (roles: string[]) => Object.fromEntries(visibleNav(roles).map((g) => [g.label, g.items.map((i) => i.label)]));

describe('menú por rol', () => {
  it('Admin ve todos los grupos y todos los ítems', () => {
    expect(menu(['Admin'])).toEqual({
      Inicio: ['Dashboard', 'Mis pendientes'],
      Comercial: ['Solicitudes', 'Leads', 'Empresas'],
      'Prospección': ['Eventos', 'Sedes', 'Importar leads'],
      'Sitio web': ['Soluciones', 'Categorías', 'Etiquetas', 'Medios'],
      'Administración': ['Usuarios', 'Configuración'],
    });
    expect(visibleNav(['Admin']).flatMap((g) => g.items)).toHaveLength(navItems.length);
  });
  it('Comercial ve Inicio, Comercial y Prospección', () => {
    expect(menu(['Comercial'])).toEqual({
      Inicio: ['Dashboard', 'Mis pendientes'],
      Comercial: ['Solicitudes', 'Leads', 'Empresas'],
      'Prospección': ['Eventos', 'Sedes', 'Importar leads'],
    });
  });
  it('Editor ve Dashboard y Sitio web', () => {
    expect(menu(['Editor'])).toEqual({ Inicio: ['Dashboard'], 'Sitio web': ['Soluciones', 'Categorías', 'Etiquetas', 'Medios'] });
  });
  it('los roles no distinguen mayúsculas y un rol desconocido solo ve el Dashboard', () => {
    expect(menu(['comercial'])).toEqual(menu(['Comercial']));
    expect(menu(['Otro'])).toEqual({ Inicio: ['Dashboard'] });
  });
});

describe('guard de rutas', () => {
  it.each([
    ['Comercial', '/soluciones', 'Soluciones'], ['Comercial', '/soluciones/abc', 'Soluciones'], ['Comercial', '/categorias', 'Categorías'], ['Comercial', '/usuarios', 'Usuarios'], ['Comercial', '/usuarios/nuevo', 'Usuarios'],
    ['Editor', '/solicitudes', 'Solicitudes'], ['Editor', '/solicitudes/1', 'Solicitudes'], ['Editor', '/leads', 'Leads'], ['Editor', '/leads/importar', 'Importar leads'], ['Editor', '/leads/123/editar', 'Leads'],
    ['Editor', '/eventos/9', 'Eventos'], ['Editor', '/sedes', 'Sedes'], ['Editor', '/pendientes', 'Mis pendientes'], ['Editor', '/empresas/1', 'Empresas'], ['Editor', '/usuarios', 'Usuarios'],
  ])('%s en %s → Dashboard con aviso', (role, path, label) => {
    expect(routeDecision('authenticated', [role], path)).toEqual({ kind: 'redirect', to: '/dashboard', denied: label });
  });
  it.each([
    ['Admin', '/usuarios/1'], ['Admin', '/soluciones'], ['Admin', '/leads/importar'],
    ['Comercial', '/leads/tablero'], ['Comercial', '/leads/importar'], ['Comercial', '/eventos/1'], ['Comercial', '/solicitudes/7'], ['Comercial', '/dashboard'],
    ['Editor', '/soluciones/nuevo'], ['Editor', '/categorias'], ['Editor', '/dashboard'], ['Editor', '/ruta-inexistente'],
  ])('%s puede abrir %s', (role, path) => {
    expect(routeDecision('authenticated', [role], path)).toEqual({ kind: 'allow' });
  });
  it('sin sesión va al login y mientras carga no decide', () => {
    expect(routeDecision('anonymous', [], '/leads')).toEqual({ kind: 'login' });
    expect(routeDecision('loading', [], '/leads')).toEqual({ kind: 'loading' });
  });
  it('el prefijo más largo define el módulo', () => {
    expect(itemForPath('/leads/importar')?.id).toBe('importar');
    expect(itemForPath('/leads/abc')?.id).toBe('leads');
    expect(itemForPath('/leadsx')).toBeUndefined();
    expect(canAccessPath(['Editor'], '/login')).toBe(true);
  });
});

describe('breadcrumb', () => {
  it('incluye el grupo de la página', () => {
    expect(breadcrumb('/eventos/1')).toEqual(['APX', 'Admin', 'Prospección']);
    expect(breadcrumb('/dashboard')).toEqual(['APX', 'Admin', 'Inicio']);
    expect(breadcrumb('/categorias')).toEqual(['APX', 'Admin', 'Sitio web']);
    expect(breadcrumb('/nada')).toEqual(['APX', 'Admin']);
  });
});

describe('grupos colapsados por usuario', () => {
  it('guarda por usuario y tolera un localStorage roto o ausente', () => {
    const store = new Map<string, string>();
    const original = globalThis.localStorage;
    Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => { store.set(k, v); } } });
    try {
      writeCollapsed('u1', ['sitio']);
      expect(readCollapsed('u1')).toEqual(['sitio']);
      expect(readCollapsed('u2')).toEqual([]);
      store.set('apx.admin.nav.collapsed.u3', '{no es json');
      expect(readCollapsed('u3')).toEqual([]);
      Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: () => { throw new Error('bloqueado'); }, setItem: () => { throw new Error('bloqueado'); } } });
      expect(readCollapsed('u1')).toEqual([]);
      expect(() => writeCollapsed('u1', ['inicio'])).not.toThrow();
    } finally {
      Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: original });
    }
  });
});
