#!/bin/sh
# Installs a packed package in a new project, and uses it from JavaScript and TypeScript.
set -eu
package=$(realpath "$1")
folder=$(mktemp -d)
cd "$folder"
npm init -y > /dev/null
npm pkg set type=module > /dev/null
npm install --no-audit --no-fund "$package" typescript@7 > /dev/null
cat > use.ts <<'TS'
import { record, waitUntil } from "@o0lp/waitr";
const order: { id: number } = await record((waits) => waitUntil(() => (waits.length ? null : { id: 42 }), { timeout: 1000 }));
if (order.id !== 42) throw new Error("wrong order");
TS
npx tsc --strict --module nodenext --target es2023 --lib es2023,dom use.ts
node use.js
echo "The package works."
