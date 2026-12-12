import { useTranslation } from 'react-i18next';

/** The Wink logo, or the glyph alone where space is short. The artwork follows the light or dark theme. */
function Brand({ glyph = false, className = '' }) {
  const { t } = useTranslation();
  const name = glyph ? 'glyph' : 'logo';
  return (
    <span className={'brand brand-' + name + ' ' + className}>
      <img className="for-light" src={'/brand/' + name + '-light.png'} alt={t('app.name')} />
      <img className="for-dark" src={'/brand/' + name + '-dark.png'} alt={t('app.name')} />
    </span>
  );
}

export default Brand;
