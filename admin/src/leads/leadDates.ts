const pad = (value: number) => String(value).padStart(2, '0');

/** ISO (UTC) → valor de un input datetime-local en la hora del navegador. */
export const toLocalInput = (iso?: string | null): string => {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
};

/** Valor de un input datetime-local (hora del navegador) → ISO en UTC, o null si está vacío o no es válido. */
export const fromLocalInput = (value?: string | null): string | null => {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
};
