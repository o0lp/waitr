#!/bin/sh
# Installs a packed package in a new project, and uses it from TypeScript, and from JavaScript with import and require.
set -eu
package=$(realpath "$1")
folder=$(mktemp -d)
cd "$folder"
npm init -y > /dev/null
npm install --no-audit --no-fund "$package" typescript@7 > /dev/null
cat > use.mts <<'TS'
import { record, waitUntil } from "@o0lp/waitr";
const use = async () => {
  const order: { id: number } = await record((waits) => waitUntil(() => (waits.length ? null : { id: 42 }), { timeout: 1000 }));
  if (order.id !== 42) throw new Error("wrong order");
};
void use();
TS
npx tsc --strict --module nodenext --target es2024 --lib es2024,dom use.mts
cp use.mts use.cts
npx tsc --strict --module nodenext --target es2024 --lib es2024,dom use.cts
node use.mjs
node use.cjs
echo "The package works."
