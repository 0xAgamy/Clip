// @ts-check
import eslint from '@eslint/js';
import tseslint from 'typescript-eslint';
import angular from 'angular-eslint';

export default tseslint.config(
  {
    ignores: ['dist/**', '.angular/**', 'node_modules/**', 'temp/**'],
  },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.recommended,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        { type: 'attribute', prefix: 'app', style: 'kebab-case' },
      ],
      '@angular-eslint/component-selector': [
        'error',
        { type: 'element', prefix: 'app', style: 'kebab-case' },
      ],
      // Standalone migration is deferred to a separate effort.
      '@angular-eslint/prefer-standalone': 'warn',
      '@angular-eslint/prefer-inject': 'warn',
      // Intentionally off: this codebase mutates plain fields from subscriptions.
      // Switching to OnPush without signals silently stops updates (see plan file 12, T8).
      '@angular-eslint/prefer-on-push-component-change-detection': 'off',
    },
  },
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended],
    rules: {
      // Deferred: template accessibility polish, tracked separately.
      '@angular-eslint/template/click-events-have-key-events': 'warn',
      '@angular-eslint/template/interactive-supports-focus': 'warn',
      '@angular-eslint/template/label-has-associated-control': 'warn',
    },
  },
  {
    files: ['src/app/domain/**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@angular/*'],
              message: 'The domain layer must stay framework-free.',
            },
            {
              group: [
                '@application/*',
                '@infrastructure/*',
                '@presentation/*',
                '@core/*',
                '@shared/*',
                '@env/*',
              ],
              message: 'Domain must not depend on outer layers.',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['src/app/application/**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@angular/common/http', '@angular/router', '@angular/forms'],
              message:
                'Application facades must not depend on transport, routing, or forms.',
            },
            {
              group: [
                '@infrastructure/*',
                '@presentation/*',
                '@core/*',
                '@shared/*',
                '@env/*',
              ],
              message: 'Application depends only on domain and application contracts.',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['src/app/infrastructure/**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@presentation/*', '@core/*'],
              message:
                'Infrastructure is wired by core; it must not depend on presentation or core.',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['src/app/presentation/**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@infrastructure/*'],
              message:
                'Presentation must call application facades, not infrastructure adapters.',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['src/app/shared/**/*.ts'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: [
                '@domain/*',
                '@application/*',
                '@infrastructure/*',
                '@presentation/*',
                '@core/*',
              ],
              message: 'Shared UI must not depend on application layers.',
            },
          ],
        },
      ],
    },
  },
);
