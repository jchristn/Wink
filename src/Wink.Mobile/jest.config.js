const path = require('path');
const { dashboardSrc } = require('./sharing.config');

module.exports = {
  preset: 'jest-expo/ios',
  setupFiles: ['<rootDir>/jest.setup.js'],
  resolver: '<rootDir>/jest.resolver.js',
  roots: ['<rootDir>/src'],
  testMatch: ['**/__tests__/**/*.test.ts?(x)'],
  moduleNameMapper: {
    '^@/(.*)$': '<rootDir>/src/$1',
    '^@dashboard/(.*)$': path.join(dashboardSrc, '$1'),
  },
  clearMocks: true,
  testTimeout: 60000,
};
