import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import { DISCORD_URL, REPOSITORY_URL } from '../routes';

/** GitHub and Discord icon links, in the top bar and on the sign-in page. */
function ProjectLinks() {
  const { t } = useTranslation();
  return (
    <>
      <a className="icon-button" href={REPOSITORY_URL} target="_blank" rel="noopener noreferrer" aria-label={t('topbar.repository')} title={t('topbar.repository')}>
        <Icon name="github" size={18} />
      </a>
      <a className="icon-button" href={DISCORD_URL} target="_blank" rel="noopener noreferrer" aria-label={t('topbar.discord')} title={t('topbar.discord')}>
        <Icon name="discord" size={18} />
      </a>
    </>
  );
}

export default ProjectLinks;
