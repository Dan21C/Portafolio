/* eslint-disable react-refresh/only-export-components */
import { useState } from 'react';
import { BarChart3, Boxes, Building2, CalendarClock, CalendarDays, Contact, FileUp, Folder, Image, LayoutDashboard, LogOut, MapPin, Menu, Settings, Tag, Users, X } from 'lucide-react';
import { NavLink, useNavigate } from 'react-router-dom';
import { useAdminAuth } from '../auth/AdminAuthContext';
import { AdminApiError } from '../api/apiClient';

export const apiMessage = (error) => error instanceof AdminApiError && error.status === 403 ? 'No tienes permisos para realizar esta acción.' : error instanceof AdminApiError && error.status === 429 ? 'Has realizado demasiados intentos. Intenta nuevamente en unos minutos.' : error instanceof AdminApiError ? error.detail : 'No pudimos completar la operación.';
const links = [['/dashboard', LayoutDashboard, 'Dashboard'], ['/soluciones', Boxes, 'Soluciones'], ['/categorias', Folder, 'Categorías'], [null, Tag, 'Etiquetas'], [null, Image, 'Medios'], ['/solicitudes', BarChart3, 'Solicitudes'], ['/leads', Contact, 'Leads', 'leads.read'], ['/pendientes', CalendarClock, 'Mis pendientes', 'leads.read'], ['/empresas', Building2, 'Empresas', 'leads.read'], ['/eventos', CalendarDays, 'Eventos', 'leads.read'], ['/sedes', MapPin, 'Sedes', 'leads.read'], ['/leads/importar', FileUp, 'Importar leads', 'leads.write'], ['/usuarios', Users, 'Usuarios', 'users.manage'], [null, Settings, 'Configuración']];

export function Layout({ children, title, action }) {
  const navigate = useNavigate(); const { logout, hasPermission } = useAdminAuth(); const [open, setOpen] = useState(false); const [leaving, setLeaving] = useState(false);
  const signOut = async () => { if (leaving) return; setLeaving(true); await logout(); navigate('/login', { replace: true }); };
  return <div className="workspace"><aside className={open ? 'open' : ''}><div><b className="brand">APX</b><button className="close" onClick={() => setOpen(false)}><X/></button></div><small>WORKSPACE</small><nav>{links.filter(([, , , permission]) => !permission || hasPermission(permission)).map(([path, Icon, label]) => path ? <NavLink key={label} to={path} end={path === '/leads'} className={({ isActive }) => isActive ? 'active' : ''}><Icon/>{label}</NavLink> : <button key={label}><Icon/>{label}</button>)}</nav><button className="logout" disabled={leaving} onClick={signOut}><LogOut/>{leaving ? 'Cerrando…' : 'Cerrar sesión'}</button></aside><main><header><button className="menu" onClick={() => setOpen(true)}><Menu/></button><div><p>APX / ADMIN</p><h1>{title}</h1></div>{action}</header>{children}</main></div>;
}
