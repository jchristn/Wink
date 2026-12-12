import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Tabs from './Tabs';
import JsonViewer from './JsonViewer';
import { SNIPPET_LANGUAGES, buildSnippets } from '../utils/snippets';

/** Generated request snippets (cURL, fetch, Python, C#). Recomputed on every change. */
function SnippetPanel({ method, url, body }) {
  const { t } = useTranslation();
  const [lang, setLang] = useState('curl');
  const snippets = useMemo(() => buildSnippets({ method, url, body }), [method, url, body]);
  return (
    <div className="snippet-panel">
      <Tabs size="sm" label={t('snippets.title')} active={lang} onChange={setLang} tabs={SNIPPET_LANGUAGES.map((l) => ({ id: l.id, label: t('snippets.languages.' + l.id) }))}>
        <JsonViewer value={snippets[lang]} maxHeight={320} />
        <p className="help-text">{t('snippets.keyNote')}</p>
      </Tabs>
    </div>
  );
}

export default SnippetPanel;
