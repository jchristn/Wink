import { Navigate, useLocation } from 'react-router-dom';

/**
 * The Motion page became two views of Footage: its heatmap is the timeline's Heatmap, and its recent motion is the events
 * in Pictures. Old links and bookmarks land on the matching view, with their filters.
 */
function MotionRedirect() {
  const { search } = useLocation();
  const old = new URLSearchParams(search);
  const next = new URLSearchParams();
  const range = old.get('range');
  if (old.get('tab') === 'heatmap') {
    next.set('view', 'heatmap');
    if (range) next.set('range', range);
    return <Navigate to={'/dashboard/timeline?' + next} replace />;
  }
  next.set('layout', 'pictures');
  for (const key of ['range', 'camera', 'fromUtc', 'toUtc']) if (old.get(key)) next.set(key, old.get(key));
  return <Navigate to={'/dashboard/events?' + next} replace />;
}

export default MotionRedirect;
