// Rules of the AI connection form. The server sends the fields.
import type { AiField } from './types';

/** Prefix of secrets that are environment variables of a harness. */
export const ENV_PREFIX = 'env:';

/** True when a field applies, given the values entered so far. */
export function isFieldShown(field: AiField, values: Record<string, string>, fields: AiField[] = []): boolean {
  if (!field.ShowWhenField) return true;
  const other = fields.find((f) => f.Name === field.ShowWhenField);
  const value = values[field.ShowWhenField] || other?.Default || '';
  return (field.ShowWhenValue || '').split('|').includes(value);
}

export function isSecretField(field: AiField): boolean {
  return field.Type === 'Secret' || field.Type === 'SecretText';
}

/** True for a name that a program can use as an environment variable. */
export function isEnvironmentName(name: string): boolean {
  return /^[A-Za-z_][A-Za-z0-9_]*$/.test(name);
}
