// Copies the pinned Scalar API Reference bundle (@scalar/api-reference, #557) into wwwroot/lib/scalar so the site serves it
// itself: no CDN. Source maps and the ES-module build are left out (20 MB, unused). The standalone bundle loads its chunks/ lazily,
// relative to its own URL, so the whole dist/browser tree is copied. wwwroot/lib/ is gitignored (generated at every build).
import { cpSync, rmSync, mkdirSync, copyFileSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const pkg = join(root, 'node_modules', '@scalar', 'api-reference');
const source = join(pkg, 'dist', 'browser');
const target = join(root, 'wwwroot', 'lib', 'scalar');

if (!existsSync(source)) {
    console.error(`Scalar bundle not found in ${source}: run \`npm ci\` first.`);
    process.exit(1);
}

rmSync(target, { recursive: true, force: true });
mkdirSync(target, { recursive: true });
cpSync(source, target, { recursive: true, filter: (file) => !file.endsWith('.map') && !file.endsWith('standalone.esm.js') });
copyFileSync(join(pkg, 'LICENSE'), join(target, 'LICENSE'));
console.log(`Scalar bundle copied to ${target}`);
