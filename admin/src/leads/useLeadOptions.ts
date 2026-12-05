import { useEffect, useState } from 'react';
import { apiMessage } from '../ui/Layout';
import { leadsRepository, type LeadOptions } from './leadsRepository';

let optionsCache: LeadOptions | null = null;

/** Vuelve a pedir las opciones la próxima vez (p. ej. después de crear o borrar un evento). */
export const invalidateLeadOptions = () => { optionsCache = null; };

/** Catálogos de los formularios de leads (responsables, fuentes, segmentos, eventos), compartidos entre pantallas. */
export function useLeadOptions() {
  const [options, setOptions] = useState<LeadOptions | null>(optionsCache);
  const [error, setError] = useState('');
  useEffect(() => {
    if (optionsCache) return;
    let active = true;
    leadsRepository.getOptions().then((value) => { optionsCache = value; if (active) setOptions(value); }).catch((value) => { if (active) setError(apiMessage(value)); });
    return () => { active = false; };
  }, []);
  return { options, error };
}
