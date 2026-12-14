import { useEffect, useId, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import PageHeader from './PageHeader';
import DataTable from './DataTable';
import Pagination from './Pagination';
import ConfirmModal from './ConfirmModal';
import Modal from './Modal';
import RecordForm, { requiredErrors } from './RecordForm';
import { ErrorBanner } from './States';
import { JsonViewerModal } from './JsonViewer';
import CopyableId from './CopyableId';
import Icon from './Icon';
import useRemote from '../hooks/useRemote';
import useInterval from '../hooks/useInterval';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import usePersistedState from '../hooks/usePersistedState';
import { STORAGE_KEYS } from '../utils/storage';
import { describeError } from '../utils/errors';
import { isoToLocalInput, localInputToIso } from '../utils/ranges';

const ORDERINGS = ['CreatedDescending', 'CreatedAscending', 'NameAscending', 'NameDescending'];

/**
 * List page for one kind of record: server paging, search, filters, ordering, column picker, row menu, create, edit,
 * duplicate, JSON, and single or bulk delete. Pages describe their columns, filters, and form; this does the rest.
 *
 * Filters: { name, label, type: 'select' | 'datetime', options }. Form fields: see RecordForm. `refresh` is the page's
 * auto-refresh in seconds until the person picks one, and `follow` may return milliseconds to poll faster while something
 * in the rows shown is going on, or null. `embedded` shows the table as a section of a
 * page with a heading instead of the page header, and `baseQuery` adds fixed filters to every request. `notice` is shown
 * between the header and the table.
 */
function ResourceView({
  collection,
  title,
  summary,
  columns,
  fields = [],
  filters = [],
  nameOf = (r) => r.Name || r.Id,
  blank = {},
  operations = { create: true, update: true, remove: true },
  searchable = true,
  ordered = true,
  isLocked = () => false,
  onOpen = null,
  onCreate = null,
  extraActions = () => [],
  onCreated = null,
  toBody = (v) => v,
  deleteMessage = null,
  deleteLabel = null,
  editLabel = null,
  emptyTitle = null,
  emptyMessage = null,
  headerActions = null,
  refresh = 0,
  follow = null,
  version = 0,
  rowClassName = null,
  bulkExtra = null,
  embedded = false,
  baseQuery = null,
  notice = null,
  children = null
}) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [search, setSearch] = useSearchParams();
  const [pageSize, setPageSize] = usePersistedState(STORAGE_KEYS.pageSize(collection), 25);
  const [draft, setDraft] = useState(search.get('search') || '');
  const [json, setJson] = useState(null);
  const [edit, setEdit] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});
  const [saveError, setSaveError] = useState(null);
  const [saving, setSaving] = useState(false);
  const [doomed, setDoomed] = useState(null);
  const [deleteError, setDeleteError] = useState(null);

  const { create: canCreate = false, update: canUpdate = false, remove: canRemove = false } = operations;

  const pageNumber = Math.max(1, parseInt(search.get('page') || '1', 10) || 1);
  const ordering = ORDERINGS.includes(search.get('ordering')) ? search.get('ordering') : 'CreatedDescending';
  const query = { ordering, search: search.get('search') || '' };
  for (const f of filters) query[f.name] = search.get(f.name) || '';
  const filtered = !!query.search || filters.some((f) => query[f.name]);
  const key = JSON.stringify(query);
  const baseKey = JSON.stringify(baseQuery);

  const list = useRemote(() => apiClient.list(collection, { ...baseQuery, ...query, maxResults: pageSize, skip: (pageNumber - 1) * pageSize }), [apiClient, collection, key, baseKey, pageNumber, pageSize, version]);
  useAutoRefreshTick(list.reload);
  useInterval(list.reload, follow ? follow((list.data && list.data.items) || []) : null);
  const total = (list.data && list.data.totalCount) || 0;

  const patch = (values) => {
    const next = new URLSearchParams(search);
    for (const [k, v] of Object.entries(values)) {
      if (v) next.set(k, v);
      else next.delete(k);
    }
    if (!('page' in values)) next.delete('page');
    setSearch(next, { replace: true });
  };

  // Deleting the last record of the last page would otherwise leave an empty page.
  const lastPage = Math.max(1, Math.ceil(total / pageSize));
  useEffect(() => {
    if (list.data && pageNumber > lastPage) patch({ page: lastPage > 1 ? String(lastPage) : '' });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [list.data, pageNumber, lastPage]);

  const openForm = (values, id = null) => {
    setFieldErrors({});
    setSaveError(null);
    setEdit({ id, values });
  };
  const create = () => (onCreate ? onCreate() : openForm({ ...blank }));
  const editable = fields.filter((f) => !(f.createOnly && edit && edit.id) && !(f.editOnly && edit && !edit.id));

  const canEdit = (row) => canUpdate && fields.length > 0 && !isLocked(row);
  const open = (row) => {
    if (onOpen) onOpen(row);
    else if (canEdit(row)) openForm({ ...row }, row.Id);
    else setJson(row);
  };

  const changeForm = (values) => {
    setEdit((e) => ({ ...e, values: { ...e.values, ...values } }));
    setFieldErrors((e) => Object.fromEntries(Object.entries(e).filter(([k]) => !(k in values))));
  };

  const save = async (e) => {
    e.preventDefault();
    const errors = requiredErrors(editable, edit.values, t('form.required'));
    setFieldErrors(errors);
    if (Object.keys(errors).length) return;
    setSaving(true);
    setSaveError(null);
    try {
      const body = toBody(edit.values, !edit.id);
      const result = edit.id ? await apiClient.update(collection, edit.id, body) : await apiClient.create(collection, body);
      setEdit(null);
      notify('success', edit.id ? 'form.saved' : 'form.created');
      if (!edit.id && onCreated) onCreated(result);
      list.reload();
    } catch (err) {
      setSaveError(err);
    } finally {
      setSaving(false);
    }
  };

  const remove = async () => {
    let done = 0;
    try {
      for (const row of doomed) {
        await apiClient.remove(collection, row.Id);
        done += 1;
      }
      setDoomed(null);
      notify('success', 'form.deleted', { count: done });
    } catch (err) {
      setDoomed((rows) => rows.slice(done));
      setDeleteError(describeError(t, err));
    }
    list.reload();
  };

  const askDelete = (rows) => {
    setDeleteError(null);
    setDoomed(rows);
  };

  const duplicate = (row) => {
    const copy = { ...blank };
    for (const f of fields) if (f.name in row && f.type !== 'password') copy[f.name] = row[f.name];
    if ('Name' in copy) copy.Name = t('form.copyOf', { name: row.Name });
    openForm(copy);
  };

  const actions = (row) => [
    ...extraActions(row),
    { id: 'edit', label: editLabel || t('form.edit'), icon: 'edit', hidden: !canEdit(row), onClick: () => openForm({ ...row }, row.Id) },
    { id: 'duplicate', label: t('form.duplicate'), icon: 'duplicate', hidden: !canCreate || !fields.length, onClick: () => duplicate(row) },
    { id: 'json', label: t('common.viewJson'), icon: 'code', onClick: () => setJson(row) },
    { id: 'delete', label: deleteLabel || t('common.delete'), icon: 'trash', danger: true, hidden: !canRemove, disabled: isLocked(row) || !!row.IsProtected, onClick: () => askDelete([row]) }
  ];

  const allColumns = [
    ...columns,
    ...(columns.some((c) => c.key === 'CreatedUtc')
      ? []
      : [{ key: 'CreatedUtc', label: t('form.createdAt'), defaultHidden: true, nowrap: true, render: (r) => formatDateTime(r.CreatedUtc, locale, { dateStyle: 'short', timeStyle: 'short' }) }]),
    { key: 'Id', label: t('form.id'), defaultHidden: true, render: (r) => <CopyableId value={r.Id} /> }
  ];

  const toolbar = (
    <form
      className="filter-bar"
      onSubmit={(e) => {
        e.preventDefault();
        patch({ search: draft.trim() });
      }}
    >
      {searchable ? (
        <div className="form-field form-field-xs">
          <label htmlFor={ids + 'search'} className="field-label">
            {t('form.search')}
          </label>
          <input id={ids + 'search'} type="search" value={draft} onChange={(e) => setDraft(e.target.value)} onBlur={() => draft.trim() !== query.search && patch({ search: draft.trim() })} />
        </div>
      ) : null}
      {filters.map((f) => (
        <div key={f.name} className="form-field form-field-xs">
          <label htmlFor={ids + f.name} className="field-label">
            {f.label}
          </label>
          {f.type === 'datetime' ? (
            <input id={ids + f.name} type="datetime-local" value={isoToLocalInput(query[f.name])} onChange={(e) => patch({ [f.name]: localInputToIso(e.target.value) })} />
          ) : (
            <select id={ids + f.name} className="select-compact" value={query[f.name]} onChange={(e) => patch({ [f.name]: e.target.value })}>
              <option value="">{t('common.any')}</option>
              {f.options.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </select>
          )}
        </div>
      ))}
      {ordered ? (
        <div className="form-field form-field-xs">
          <label htmlFor={ids + 'ordering'} className="field-label">
            {t('form.ordering')}
          </label>
          <select id={ids + 'ordering'} className="select-compact" value={ordering} onChange={(e) => patch({ ordering: e.target.value === 'CreatedDescending' ? '' : e.target.value })}>
            {ORDERINGS.map((o) => (
              <option key={o} value={o}>
                {t('enums.ordering.' + o)}
              </option>
            ))}
          </select>
        </div>
      ) : null}
      {filtered ? (
        <button
          type="button"
          className="button button-link button-sm filter-clear"
          onClick={() => {
            setDraft('');
            setSearch(new URLSearchParams(), { replace: true });
          }}
        >
          {t('filters.clear')}
        </button>
      ) : null}
    </form>
  );

  const createButton =
    canCreate && (fields.length || onCreate) ? (
      <button type="button" className="button button-primary" onClick={create}>
        <Icon name="plus" />
        {t('form.add')}
      </button>
    ) : null;
  const Wrapper = embedded ? 'section' : 'div';

  return (
    <Wrapper className={embedded ? 'stack' : 'view'} aria-labelledby={embedded ? ids + 'title' : undefined}>
      {embedded ? (
        <div className="section-head">
          <h2 id={ids + 'title'} className="section-title">
            {title}
          </h2>
          {headerActions || createButton ? (
            <div className="section-filters">
              {headerActions}
              {createButton}
            </div>
          ) : null}
        </div>
      ) : (
        <PageHeader
          title={title}
          summary={summary}
          refresh={refresh}
          actions={
            <>
              {headerActions}
              {createButton}
            </>
          }
        />
      )}
      {notice}
      <DataTable
        tableId={collection}
        columns={allColumns}
        rows={(list.data && list.data.items) || []}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        onRowClick={open}
        rowActions={actions}
        rowClassName={rowClassName}
        toolbar={toolbar}
        selectable={canRemove}
        bulkActions={(rows) => {
          const removable = rows.filter((r) => !isLocked(r) && !r.IsProtected);
          return (
            <>
              {bulkExtra ? bulkExtra(rows) : null}
              <button type="button" className="button button-danger button-sm" disabled={!removable.length} onClick={() => askDelete(removable)}>
                <Icon name="trash" />
                {deleteLabel || t('common.delete')}
              </button>
            </>
          );
        }}
        emptyTitle={filtered ? t('form.noMatches') : emptyTitle || t('table.empty')}
        emptyMessage={filtered ? t('form.noMatchesHelp') : emptyMessage}
        pagination={
          <Pagination
            pageNumber={pageNumber}
            pageSize={pageSize}
            totalCount={total}
            onPageChange={(p) => patch({ page: p > 1 ? String(p) : '' })}
            onPageSizeChange={(size) => {
              setPageSize(size);
              patch({ page: '' });
            }}
            onRefresh={list.reload}
            loading={list.loading}
          />
        }
      />
      <Modal
        open={!!edit}
        onClose={() => setEdit(null)}
        title={edit && edit.id ? t('form.editTitle', { name: nameOf(edit.values) }) : t('form.add')}
        headerExtra={edit && edit.id ? <CopyableId value={edit.id} /> : null}
        footer={
          <>
            <button type="button" className="button button-secondary" onClick={() => setEdit(null)} disabled={saving}>
              {t('common.cancel')}
            </button>
            <button type="submit" form={ids + 'form'} className="button button-primary" disabled={saving}>
              {saving ? t('common.saving') : t('common.save')}
            </button>
          </>
        }
      >
        {edit ? (
          <form id={ids + 'form'} onSubmit={save} noValidate>
            <RecordForm fields={editable} values={edit.values} errors={fieldErrors} disabled={saving} onChange={changeForm} />
            {saveError ? <ErrorBanner error={saveError} /> : null}
          </form>
        ) : null}
      </Modal>
      <JsonViewerModal open={!!json} onClose={() => setJson(null)} title={title} subtitle={json && json.Id} value={json} filename={json ? json.Id + '.json' : null} />
      <ConfirmModal
        open={!!doomed}
        danger
        title={deleteLabel || t('common.delete')}
        message={doomed ? (doomed.length === 1 ? t('form.deleteOne', { name: nameOf(doomed[0]) }) : t('form.deleteMany', { count: doomed.length })) : ''}
        detail={deleteMessage}
        confirmLabel={deleteLabel || t('common.delete')}
        error={deleteError}
        onCancel={() => setDoomed(null)}
        onConfirm={remove}
      />
      {typeof children === 'function' ? children(list.reload) : children}
    </Wrapper>
  );
}

export default ResourceView;
