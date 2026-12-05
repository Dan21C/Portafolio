/* eslint-disable react-refresh/only-export-components */
import { useState } from 'react';
import { ChevronDown, LogOut, Menu, X } from 'lucide-react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import { breadcrumb, itemForPath, readCollapsed, visibleNav, writeCollapsed } from './navConfig';
import { useAdminAuth } from '../auth/AdminAuthContext';
import { AdminApiError } from '../api/apiClient';

export const apiMessage = (error) => error instanceof AdminApiError && error.status === 403 ? 'No tienes permisos para realizar esta acción.' : error instanceof AdminApiError && error.status === 429 ? 'Has realizado demasiados intentos. Intenta nuevamente en unos minutos.' : error instanceof AdminApiError ? error.detail : 'No pudimos completar la operación.';

export function Layout({ children, title, action }) {
  const navigate = useNavigate(); const location = useLocation(); const { logout, roles, user } = useAdminAuth(); const [open, setOpen] = useState(false); const [leaving, setLeaving] = useState(false);
  const [collapsed, setCollapsed] = useState(() => readCollapsed(user?.id));
  const activeGroup = itemForPath(location.pathname)?.group;
  const toggle = (id) => { const next = collapsed.includes(id) ? collapsed.filter((x) => x !== id) : [...collapsed, id]; setCollapsed(next); writeCollapsed(user?.id, next); };
  const denied = location.state?.denied;
  const signOut = async () => { if (leaving) return; setLeaving(true); await logout(); navigate('/login', { replace: true }); };
  return <div className="workspace"><aside className={open ? 'open' : ''}><div><b className="brand">APX</b><button className="close" onClick={() => setOpen(false)}><X/></button></div><small>WORKSPACE</small><nav aria-label="Menú principal">{visibleNav(roles).map((group) => { const isOpen = group.id === activeGroup || !collapsed.includes(group.id); return <section className="navGroup" key={group.id} data-group={group.id}><button type="button" className="navGroupTitle" aria-expanded={isOpen} disabled={group.id === activeGroup} onClick={() => toggle(group.id)}><span>{group.label}</span><ChevronDown className={isOpen ? 'open' : ''}/></button>{isOpen && group.items.map(({ id, path, icon: Icon, label, end }) => path ? <NavLink key={id} to={path} end={end} className={({ isActive }) => isActive ? 'active' : ''}><Icon/>{label}</NavLink> : <button key={id} disabled title="Próximamente"><Icon/>{label}</button>)}</section>; })}</nav><button className="logout" disabled={leaving} onClick={signOut}><LogOut/>{leaving ? 'Cerrando…' : 'Cerrar sesión'}</button></aside><main><header><button className="menu" onClick={() => setOpen(true)}><Menu/></button><div><p aria-label="Ruta">{[...breadcrumb(location.pathname), title].filter(Boolean).join(' / ').toUpperCase()}</p><h1>{title}</h1></div>{action}</header>{denied && <p className="notice deniedNotice" role="alert">No tienes acceso a {denied}. Te trajimos al Dashboard.</p>}{children}</main></div>;
}
