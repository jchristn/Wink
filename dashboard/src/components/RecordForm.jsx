import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { isoToLocalInput, localInputToIso } from '../utils/ranges';

/**
 * Form fields from a list: { name, type, label, help, required, options, min, max, wide, showIf(values) }.
 * Types: text, email, password, number, range, select, bool, textarea, datetime.
 */
function RecordForm({ fields, values, onChange, errors = {}, disabled = false }) {
  const { t } = useTranslation();
  const ids = useId();

  const control = (f, id) => {
    const value = values[f.name];
    const common = { id, disabled: disabled || f.disabled, 'aria-invalid': !!errors[f.name] || undefined };
    const text = (e) => onChange({ [f.name]: e.target.value });
    switch (f.type) {
      case 'select':
        return (
          <select {...common} value={value ?? ''} onChange={(e) => onChange({ [f.name]: e.target.value || null })}>
            {f.placeholder ? <option value="">{f.placeholder}</option> : null}
            {f.options.map((o) => (
              <option key={o.value} value={o.value}>
                {o.label}
              </option>
            ))}
          </select>
        );
      case 'bool':
        return (
          <label className="toggle-row">
            <input {...common} type="checkbox" checked={!!value} onChange={(e) => onChange({ [f.name]: e.target.checked })} />
            <span>{value ? t('common.enabled') : t('common.disabled')}</span>
          </label>
        );
      case 'textarea':
        return <textarea {...common} rows={3} value={value ?? ''} onChange={text} />;
      case 'number':
        return <input {...common} type="number" min={f.min} max={f.max} value={value ?? ''} onChange={(e) => onChange({ [f.name]: e.target.value === '' ? '' : Number(e.target.value) })} />;
      case 'range':
        return (
          <div className="range-row">
            <input {...common} type="range" min={f.min} max={f.max} value={value ?? f.min} onChange={(e) => onChange({ [f.name]: Number(e.target.value) })} />
            <output htmlFor={id}>{value}</output>
          </div>
        );
      case 'datetime':
        return <input {...common} type="datetime-local" value={isoToLocalInput(value)} onChange={(e) => onChange({ [f.name]: localInputToIso(e.target.value) || null })} />;
      default:
        return (
          <input
            {...common}
            type={f.type || 'text'}
            className={f.mono ? 'mono' : undefined}
            value={value ?? ''}
            onChange={text}
            placeholder={f.placeholder}
            autoComplete={f.type === 'password' ? 'new-password' : 'off'}
            spellCheck={false}
          />
        );
    }
  };

  return (
    <div className="settings-grid">
      {fields
        .filter((f) => !f.showIf || f.showIf(values))
        .map((f) => {
          const id = ids + f.name;
          return (
            <div key={f.name} className={'form-field' + (f.wide ? ' field-grid-wide' : '')}>
              <label htmlFor={id} className="field-label">
                {f.label}
                {f.required ? (
                  <span className="required-mark" aria-hidden="true">
                    *
                  </span>
                ) : null}
              </label>
              {control(f, id)}
              {f.help ? <p className="help-text">{f.help}</p> : null}
              {errors[f.name] ? (
                <div className="field-error" role="alert">
                  {errors[f.name]}
                </div>
              ) : null}
            </div>
          );
        })}
    </div>
  );
}

/** Messages for required fields that are empty. */
export function requiredErrors(fields, values, message) {
  const errors = {};
  for (const f of fields) {
    if (!f.required || (f.showIf && !f.showIf(values))) continue;
    const v = values[f.name];
    if (v === null || v === undefined || String(v).trim() === '') errors[f.name] = message;
  }
  return errors;
}

export default RecordForm;
