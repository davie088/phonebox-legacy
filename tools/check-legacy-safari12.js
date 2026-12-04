'use strict';
// Conservative syntax gate for Safari 12: the client deliberately uses ES5 syntax.
// Runtime APIs and CSS still require separate compatibility checks and a physical device.
const fs = require('fs');
const path = require('path');
const playwrightDir = path.dirname(require.resolve('playwright'));
const babel = require(path.join(playwrightDir, 'lib/transform/babelBundle.js'));
const source = path.join(__dirname, '../agent/PhoneBox.Agent/LegacyWeb/app.js');
const ast = babel.babelParse(fs.readFileSync(source, 'utf8'), source, false);
const forbidden = new Set(['ArrowFunctionExpression', 'ClassDeclaration', 'ClassExpression', 'TemplateLiteral',
  'TaggedTemplateExpression', 'OptionalMemberExpression', 'OptionalCallExpression', 'ImportExpression',
  'ImportDeclaration', 'ExportNamedDeclaration', 'ExportDefaultDeclaration', 'SpreadElement', 'RestElement',
  'ObjectPattern', 'ArrayPattern', 'AssignmentPattern', 'ForOfStatement', 'MetaProperty', 'BigIntLiteral']);
const errors = [];
babel.traverse(ast, { enter(p) {
  const n = p.node;
  if (forbidden.has(n.type) || (n.type === 'VariableDeclaration' && n.kind !== 'var') ||
      (n.type === 'LogicalExpression' && n.operator === '??') ||
      (n.type === 'AssignmentExpression' && /^(\|\||&&|\?\?)=$/.test(n.operator)) ||
      ((n.type === 'FunctionDeclaration' || n.type === 'FunctionExpression') && (n.async || n.generator)) ||
      (n.type === 'RegExpLiteral' && (/\(\?<([=!])/.test(n.pattern) || /[sdy]/.test(n.flags))))
    errors.push(n.type + ' at line ' + n.loc.start.line);
} });
if (errors.length) { process.stderr.write(errors.join('\n') + '\n'); process.exitCode = 1; }
else process.stdout.write('PASS: Safari 12 conservative ES5 syntax gate (runtime APIs not covered)\n');
