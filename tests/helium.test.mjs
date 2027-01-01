import assert from 'node:assert/strict'
import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import test from 'node:test'
import vm from 'node:vm'

const read = path => readFileSync(new URL('../' + path, import.meta.url), 'utf8')
const manifest = JSON.parse(read('helium/manifest.json'))
const worker = new vm.Script(read('helium/' + manifest.background.service_worker))

test('the bundled extension matches the native host and desktop version', () => {
  const hash = createHash('sha256').update(Buffer.from(manifest.key, 'base64')).digest('hex')
  const id = [...hash.slice(0, 32)].map(digit => 'abcdefghijklmnop'[parseInt(digit, 16)]).join('')
  assert.ok(read('src/Helium.vb').includes('chrome-extension://' + id + '/'))
  assert.ok(read('Mixer.vbproj').includes('<Version>' + manifest.version + '</Version>'))
  for (const script of manifest.content_scripts) {
    for (const file of script.js) new vm.Script(read('helium/' + file))
  }
})

test('Helium can resolve the extension labels in English and German', () => {
  assert.equal(manifest.default_locale, 'en')
  for (const locale of ['en', 'de']) {
    const messages = JSON.parse(read('helium/_locales/' + locale + '/messages.json'))
    for (const label of [manifest.name, manifest.description, manifest.action.default_title]) {
      const [, key] = /^__MSG_(.+)__$/.exec(label)
      assert.ok(messages[key].message.trim())
    }
  }
})

function event() {
  const listeners = []
  return {
    addListener: fn => listeners.push(fn),
    emit: (...args) => listeners.forEach(fn => fn(...args))
  }
}

function port() {
  return {
    messages: [],
    onMessage: event(),
    onDisconnect: event(),
    postMessage(message) { this.messages.push(structuredClone(message)) }
  }
}

test('the worker isolates tab commands, skips private tabs and disconnects when idle', () => {
  const host = port()
  let disconnected = false
  host.disconnect = () => { disconnected = true }
  const onConnect = event()
  const chrome = {
    runtime: { onConnect, connectNative(name) {
      assert.equal(name, 'app.volumemixer.helium')
      return host
    } },
    tabs: { onUpdated: event() },
    action: { onClicked: event() }
  }
  worker.runInNewContext({ chrome, clearTimeout, setTimeout })
  function play(id, incognito = false) {
    const frame = port()
    frame.name = 'media'
    frame.sender = { tab: { id, incognito }, frameId: 0 }
    onConnect.emit(frame)
    frame.onMessage.emit({ title: 'Tab ' + id, volume: 70, muted: false, revision: 0 })
    return frame
  }
  play(1, true)
  assert.equal(host.messages.length, 0)
  const a = play(2)
  const b = play(3)
  assert.deepEqual(host.messages.at(-1).tabs.map(tab => tab.id), [2, 3])
  const command = { id: 2, volume: 175, revision: 1 }
  host.onMessage.emit(command)
  assert.deepEqual(a.messages, [command])
  assert.deepEqual(b.messages, [])
  a.onDisconnect.emit()
  assert.deepEqual(host.messages.at(-1).tabs.map(tab => tab.id), [3])
  assert.equal(disconnected, false)
  b.onDisconnect.emit()
  assert.equal(disconnected, true)
})
