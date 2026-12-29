// Rewrites tracked and new text files whose line endings differ from the eol that .gitattributes sets, in this checkout and every worktree
const { execFileSync } = require('child_process');
const fs = require('fs');
const path = require('path');

const worktrees = execFileSync('git', ['worktree', 'list', '--porcelain'], { cwd: __dirname }).toString('utf8')
  .split(/\r?\n/).filter((line) => line.startsWith('worktree ')).map((line) => line.slice(9));

for (const root of worktrees) {
  // A deleted folder stays listed until git prunes it
  if (!fs.existsSync(root)) continue;
  const out = execFileSync('git', ['ls-files', '--eol', '-co', '--exclude-standard', '-z'], { cwd: root });

  for (const entry of out.toString('utf8').split('\0')) {
    const tab = entry.indexOf('\t');
    if (tab < 0) continue;
    const info = entry.slice(0, tab);
    const work = info.split(/\s+/)[1];
    const want = /eol=(crlf|lf)/.exec(info)?.[1];
    if (!want || work === `w/${want}` || work === 'w/' || work === 'w/none') continue;

    const file = path.join(root, entry.slice(tab + 1));
    if (!fs.existsSync(file)) continue;
    const bytes = fs.readFileSync(file);
    if (bytes.includes(0)) continue;

    const text = bytes.toString('utf8').replace(/\r*\n|\r$/g, '\n');
    fs.writeFileSync(file, want === 'crlf' ? text.replace(/\n/g, '\r\n') : text);
    console.error(`line endings fixed: ${entry.slice(tab + 1)}`);
  }
}
