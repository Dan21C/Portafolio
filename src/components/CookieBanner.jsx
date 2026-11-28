import { useEffect, useState } from 'react';
import { applyConsent, readConsent, saveConsent } from '../analytics/tracking';
import styles from './CookieBanner.module.css';

/** Aviso de cookies: la publicidad (Meta, LinkedIn, Google Ads) solo se activa si aceptan. */
export default function CookieBanner() {
  const [choice, setChoice] = useState(readConsent);

  useEffect(() => {
    if (choice) applyConsent(choice);
  }, [choice]);

  if (choice || typeof window === 'undefined') return null;

  const choose = (value) => {
    saveConsent(value);
    setChoice(value);
  };

  return (
    <section className={styles.banner} role="region" aria-label="Aviso de cookies">
      <p>
        Usamos cookies de analítica para entender cómo se usa el sitio. Si lo aceptas, también usamos
        cookies de publicidad para medir nuestras campañas. <a href="/politica-de-privacidad#cookies">Más información</a>
      </p>
      <div className={styles.actions}>
        <button type="button" className={styles.secondary} onClick={() => choose('denied')}>Solo necesarias</button>
        <button type="button" className={styles.primary} onClick={() => choose('granted')}>Aceptar</button>
      </div>
    </section>
  );
}
