// Audit: every `case "channel"` in the C# Rpc dispatcher must be a channel the
// GenOffice preload actually uses (invoke/send/on), otherwise it is a typo that
// silently falls through to the default null reply.
//
//   node audit-channels.mjs <preload.ts> <Server.cs>
//
// Exits 1 when a dispatcher case matches no real channel. Channels the preload
// defines but the dispatcher does not handle are reported for information only —
// most are AI/Zotero/print channels this host intentionally stubs.
import fs from 'node:fs'

const preload = process.argv[2]
const server = process.argv[3]
if (!preload || !server) {
  console.error('usage: node audit-channels.mjs <preload.ts> <Server.cs>')
  process.exit(2)
}

const text = fs.readFileSync(preload, 'utf8')
const channels = new Set()
for (const m of text.matchAll(/ipcRenderer\.(?:invoke|send|sendSync|on)\(\s*'([^']+)'/g)) channels.add(m[1])

const cs = fs.readFileSync(server, 'utf8')
const cases = new Set()
for (const m of cs.matchAll(/case "([^"]+)":/g)) cases.add(m[1])

// C# switch literals from NewFile()/Rpc() that are not channels at all.
const notChannels = new Set(['docx', 'xlsx', 'pptx', 'md', 'txt'])

const unknown = [...cases].filter(
  (c) => !channels.has(c) && !notChannels.has(c) && !c.startsWith('office:') && !c.startsWith('word-host:'),
)
const unused = [...channels].filter((c) => !cases.has(c))

console.log(`preload channels: ${channels.size}, dispatcher cases: ${cases.size}`)
console.log(`cases not in preload (typos): ${unknown.length}`)
for (const c of unknown.sort()) console.log('  ! ' + c)
console.log(`preload channels with no case (stubbed): ${unused.length}`)

if (unknown.length > 0) {
  console.log('\nFAILED: the dispatcher handles channels that do not exist')
  process.exit(1)
}
console.log('\nall dispatcher channels exist in the preload')
process.exit(0)
