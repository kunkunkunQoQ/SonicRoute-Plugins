// Pre-flight verification for a local plugin directory or .srplugin package.
// Usage: node scripts/verify-plugin.mjs <path-to-folder-or-.srplugin> [...] [--source-only]
import { lstatSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { check } from './catalog.mjs';
import { checkDirectory, readPackage, sha256 } from './package.mjs';

const args = process.argv.slice(2);
const sourceOnly = args.includes('--source-only');
const targets = args.filter(a => !a.startsWith('--'));

if (targets.length === 0) {
  console.error('Usage: node scripts/verify-plugin.mjs <folder-or-.srplugin> [...] [--source-only]');
  process.exit(2);
}

let failed = 0;
for (const target of targets) {
  const full = resolve(target);
  try {
    const st = lstatSync(full);
    check(!st.isSymbolicLink(), 'Symbolic links are not supported');
    let m, digest = null;
    if (st.isDirectory()) {
      m = checkDirectory(full, { allowMissingBinaries: sourceOnly });
    } else if (st.isFile()) {
      check(full.toLowerCase().endsWith('.srplugin'), 'Archive must use .srplugin extension');
      const data = readFileSync(full);
      digest = sha256(data);
      m = readPackage(data);
    } else {
      throw new Error('Expected a directory or .srplugin file');
    }
    const stats = m._stats ?? {};
    console.log(`OK ${target}`);
    console.log(`  ID: ${m.id}  Version: ${m.version}  Runtime: ${m.runtime}/${m.entryKind}`);
    console.log(`  Permissions (${m.permissions.length}): ${m.permissions.join(', ')}`);
    const meta = [
      m.minHostVersion ? `minHostVersion=${m.minHostVersion}` : null,
      m.editions ? `editions=${m.editions.join('/')}` : null,
      m.arch ? `arch=${m.arch}` : null
    ].filter(Boolean);
    if (meta.length) console.log(`  Compatibility: ${meta.join('  ')}`);
    const sizeInfo = [`files=${stats.fileCount ?? '?'}`, `uncompressed=${stats.totalBytes ?? '?'}B`];
    if (stats.archiveBytes !== undefined) sizeInfo.push(`archive=${stats.archiveBytes}B`);
    console.log(`  Package: ${sizeInfo.join('  ')}`);
    if (digest) console.log(`  SHA-256: ${digest}`);
  } catch (error) {
    failed++;
    console.error(`FAIL ${target}: ${error.message}`);
  }
}

if (failed > 0) process.exitCode = 1;
