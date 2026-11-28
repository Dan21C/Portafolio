import Seo from '../seo/Seo';
import { staticPages } from '../seo/pages';
import LegalLayout from './legal/LegalLayout';
import { CONTACT, LEGAL_ENTITY, whatsappUrl } from '../config/site';

const Email = () => <a href={`mailto:${CONTACT.email}`}>{CONTACT.email}</a>;

function resetCookieChoice() {
  try { localStorage.removeItem('apx-cookie-consent'); } catch { /* sin almacenamiento */ }
  window.location.reload();
}

const legalIdentity = [
  LEGAL_ENTITY.name,
  LEGAL_ENTITY.nit && `NIT ${LEGAL_ENTITY.nit}`,
  LEGAL_ENTITY.address,
  LEGAL_ENTITY.city,
].filter(Boolean).join(', ');

const sections = [
  {
    id: 'quienes-somos',
    title: 'Responsable del tratamiento',
    body: (
      <>
        <p>
          {legalIdentity} ("APX", "nosotros") es responsable del tratamiento de los datos personales que
          recopilamos a través de este sitio web, de acuerdo con la Ley 1581 de 2012, el Decreto 1377 de 2013
          (compilado en el Decreto 1074 de 2015) y las demás normas colombianas de protección de datos.
        </p>
        <p>
          Canales de atención: <Email /> y WhatsApp{' '}
          <a href={whatsappUrl()} target="_blank" rel="noreferrer">{CONTACT.phoneDisplay}</a>.
        </p>
      </>
    ),
  },
  {
    id: 'datos-recopilados',
    title: 'Qué datos recopilamos',
    body: (
      <>
        <p>Cuando usas nuestros formularios de contacto o de solicitud de propuesta podemos recopilar:</p>
        <ul>
          <li>Datos de identificación: nombre, apellido, empresa y cargo.</li>
          <li>Datos de contacto: correo electrónico, teléfono, ciudad y país.</li>
          <li>Información del proyecto: tipo de servicio, presupuesto, plazos, número de asistentes y mensaje.</li>
          <li>Datos técnicos de navegación: páginas visitadas, dispositivo y origen del tráfico (ver la sección de cookies).</li>
        </ul>
        <p>
          No solicitamos datos sensibles ni datos de niñas, niños o adolescentes. Si decides compartir alguno en
          un mensaje, no es obligatorio responder y solo lo usaremos para atender tu solicitud.
        </p>
      </>
    ),
  },
  {
    id: 'finalidad',
    title: 'Para qué usamos tus datos',
    body: (
      <ul>
        <li>Responder tus solicitudes de contacto y preparar propuestas comerciales.</li>
        <li>Dar seguimiento comercial a tu proyecto por correo, teléfono o WhatsApp.</li>
        <li>Medir el funcionamiento del sitio y de nuestras campañas publicitarias.</li>
        <li>Cumplir obligaciones legales, contables y tributarias cuando aplique.</li>
      </ul>
    ),
  },
  {
    id: 'autorizacion',
    title: 'Autorización',
    body: (
      <p>
        Al marcar la casilla de aceptación en nuestros formularios nos autorizas de forma previa, expresa e
        informada a tratar tus datos para las finalidades de esta política. Guardamos registro de esa
        autorización. Puedes revocarla en cualquier momento por los canales indicados.
      </p>
    ),
  },
  {
    id: 'terceros',
    title: 'Con quién compartimos tus datos',
    body: (
      <p>
        No vendemos tus datos personales. Los compartimos solo con proveedores que nos ayudan a operar el sitio
        y a atender tu solicitud (alojamiento web, bases de datos, correo electrónico y analítica), bajo
        obligaciones de confidencialidad y seguridad. Algunos de estos proveedores almacenan información fuera de
        Colombia; en esos casos exigimos niveles adecuados de protección conforme a la ley.
      </p>
    ),
  },
  {
    id: 'derechos',
    title: 'Tus derechos',
    body: (
      <>
        <p>Como titular de tus datos tienes derecho a:</p>
        <ul>
          <li>Conocer, actualizar y rectificar tus datos.</li>
          <li>Solicitar prueba de la autorización que nos diste.</li>
          <li>Ser informado sobre el uso que le damos a tus datos.</li>
          <li>Revocar la autorización y pedir que suprimamos tus datos, cuando no exista un deber legal de conservarlos.</li>
          <li>Acceder gratuitamente a tus datos.</li>
          <li>Presentar quejas ante la Superintendencia de Industria y Comercio (SIC).</li>
        </ul>
      </>
    ),
  },
  {
    id: 'consultas-reclamos',
    title: 'Consultas y reclamos',
    body: (
      <>
        <p>
          Escríbenos a <Email /> indicando tu nombre, tu solicitud y un dato de contacto para responderte.
        </p>
        <ul>
          <li>Consultas: respondemos en un máximo de diez (10) días hábiles, prorrogables por cinco (5) días hábiles más, informándote el motivo.</li>
          <li>Reclamos (corrección, actualización, supresión o revocatoria): respondemos en un máximo de quince (15) días hábiles, prorrogables por ocho (8) días hábiles más, informándote el motivo.</li>
        </ul>
        <p>Antes de acudir a la SIC debes haber agotado este trámite con nosotros.</p>
      </>
    ),
  },
  {
    id: 'cookies',
    title: 'Cookies y tecnologías similares',
    body: (
      <>
        <ul>
          <li>Analítica: usamos Google Analytics para saber qué páginas se visitan y desde dónde llegan las visitas, sin identificarte por tu nombre.</li>
          <li>Publicidad: solo si aceptas en el aviso de cookies, usamos herramientas de Google, Meta y LinkedIn para medir los resultados de nuestras campañas.</li>
          <li>Funcionamiento: guardamos en tu navegador el tema claro u oscuro, las soluciones que agregas a "Mi proyecto" y tu elección sobre cookies.</li>
        </ul>
        <p>
          Puedes borrar las cookies desde tu navegador o{' '}
          <button type="button" onClick={resetCookieChoice} style={{ font: 'inherit', color: 'inherit', textDecoration: 'underline', background: 'none', border: 0, padding: 0, cursor: 'pointer' }}>
            cambiar tu elección de cookies
          </button>.
        </p>
      </>
    ),
  },
  {
    id: 'vigencia',
    title: 'Vigencia y cambios',
    body: (
      <p>
        Conservamos tus datos mientras sean necesarios para las finalidades descritas o mientras exista un deber
        legal de hacerlo. Podemos actualizar esta política; publicaremos cualquier cambio en esta misma página con
        su fecha de actualización.
      </p>
    ),
  },
];

const PrivacyPolicyPage = () => (
  <>
    <Seo {...staticPages.privacy} />
    <LegalLayout
      title="Política de tratamiento de datos personales"
      lead="Qué datos recopilamos, para qué los usamos y cómo puedes ejercer tus derechos sobre ellos."
      updated="28 de noviembre de 2026"
      sections={sections}
    />
  </>
);

export default PrivacyPolicyPage;
