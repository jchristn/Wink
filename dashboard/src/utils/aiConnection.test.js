import { describe, expect, it } from 'vitest';
import { buildConnection, checkConnection, startConnection } from './aiConnection';

const field = (Name, Type = 'Text', more = {}) => ({ Name, Label: Name, Type, Required: false, Default: null, Options: [], ShowWhenField: null, ShowWhenValue: null, ...more });
const BEDROCK = {
  Provider: 'Bedrock',
  Name: 'Amazon Bedrock',
  Fields: [
    field('Region', 'Text', { Required: true, Default: 'us-east-1' }),
    field('Auth', 'Choice', { Default: 'ApiKey', Options: ['ApiKey', 'Keys'] }),
    field('ApiKey', 'Secret', { Required: true, ShowWhenField: 'Auth', ShowWhenValue: 'ApiKey' }),
    field('SecretKey', 'Secret', { Required: true, ShowWhenField: 'Auth', ShowWhenValue: 'Keys|Other' }),
    field('Endpoint', 'Url')
  ]
};
const CODEX = { Provider: 'Codex', Name: 'Codex', Fields: [field('env:OPENAI_API_KEY', 'Secret')] };

describe('AI connection form', () => {
  it('asks only for fields that apply, and sends only those', () => {
    const form = startConnection(null, [BEDROCK]);
    expect(Object.keys(checkConnection(form, BEDROCK))).toEqual(['ApiKey']);
    form.values = { Auth: 'Keys', Endpoint: 'nope' };
    expect(checkConnection(form, BEDROCK)).toEqual({ SecretKey: 'form.required', Endpoint: 'ai.badUrl' });
    form.values = { Auth: 'Keys' };
    form.secrets = { SecretKey: 's' };
    expect(checkConnection(form, BEDROCK)).toEqual({});
    expect(buildConnection(form, BEDROCK)).toEqual({ Name: 'Amazon Bedrock', Provider: 'Bedrock', Model: null, Active: true, Fields: { Region: 'us-east-1', Auth: 'Keys' }, Secrets: { SecretKey: 's' } });
  });

  it('keeps stored secrets that nobody touched, and removes them on request', () => {
    const stored = { Id: 'a', Name: 'AWS', Provider: 'Bedrock', Active: true, Model: 'm', Fields: { Region: 'eu-west-1' }, SecretNames: ['ApiKey'] };
    const form = startConnection(stored, [BEDROCK]);
    expect(checkConnection(form, BEDROCK, stored.SecretNames)).toEqual({});
    expect(buildConnection(form, BEDROCK).Secrets).toEqual({});
    form.removed = ['ApiKey'];
    expect(checkConnection(form, BEDROCK, stored.SecretNames)).toEqual({ ApiKey: 'form.required' });
    expect(buildConnection(form, BEDROCK).Secrets).toEqual({ ApiKey: null });
  });

  it('handles environment variables that are not in the catalog', () => {
    const stored = { Id: 'a', Name: 'Codex', Provider: 'Codex', Active: true, Fields: {}, SecretNames: ['env:OPENAI_API_KEY', 'env:HTTPS_PROXY'] };
    const form = startConnection(stored, [CODEX]);
    expect(form.variables.map((v) => [v.name, v.stored])).toEqual([['HTTPS_PROXY', true]]);
    form.variables.push({ key: 'n1', name: 'HTTPS_PROXY', value: 'x' }, { key: 'n2', name: '1BAD', value: 'x' }, { key: 'n3', name: 'GOOD', value: 'y' }, { key: 'n4', name: '', value: '' });
    expect(checkConnection(form, CODEX, stored.SecretNames)).toEqual({ variablen1: 'ai.usedVariable', variablen2: 'ai.badVariable' });
    form.variables = form.variables.filter((v) => v.stored || v.key === 'n3');
    expect(buildConnection(form, CODEX).Secrets).toEqual({ 'env:GOOD': 'y' });
  });
});
