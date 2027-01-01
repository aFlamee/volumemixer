// The isolated content script opens a channel only while a media element plays.
const playing = new Set()
let port
let closeTimer
let reconnect
let lastSent
let lastMedia
let revision = 0
let titleWatcher
let audioContext
let pendingCommand = 0
const amplifiers = new WeakMap()

function canAmplify(media) {
  if (media.mediaKeys || media.srcObject || !media.currentSrc) return false
  const url = new URL(media.currentSrc, document.baseURI)
  // Cross-origin elements without CORS would become silent if connected to Web Audio.
  return url.protocol === 'data:' || url.origin === location.origin || media.crossOrigin !== null
}

async function prepareGain(mediaList) {
  if (!mediaList.every(canAmplify)) return false
  audioContext ??= new AudioContext({ latencyHint: 'interactive' })
  if (audioContext.state !== 'running') {
    await Promise.race([audioContext.resume(), new Promise(resolve => setTimeout(resolve, 750))])
  }
  if (audioContext.state !== 'running') return false
  for (const media of mediaList) {
    if (amplifiers.has(media)) continue
    const node = audioContext.createGain()
    node.connect(audioContext.destination)
    const source = audioContext.createMediaElementSource(media)
    source.connect(node)
    amplifiers.set(media, node)
  }
  return true
}

async function adjust({ volume, muted, revision: nextRevision }) {
  const ticket = ++pendingCommand
  const targets = [...playing]
  let allowed = true
  if (volume > 100) {
    try {
      allowed = await prepareGain(targets)
    } catch {
      allowed = false
    }
  }
  if (ticket !== pendingCommand || !port) return
  revision = nextRevision
  for (const media of targets) {
    if (!playing.has(media)) continue
    if (typeof volume === 'number' && allowed) {
      const gain = amplifiers.get(media)
      if (gain) gain.gain.value = Math.max(1, Math.min(2, volume / 100))
      media.volume = Math.max(0, Math.min(1, volume / 100))
    }
    if (typeof muted === 'boolean') media.muted = muted
  }
  report(!allowed)
}

function report(unavailable = false) {
  if (!playing.size) return
  clearTimeout(closeTimer)
  if (!port) {
    if (!chrome.runtime?.id) return
    const title = document.querySelector('title')
    if (title && !titleWatcher) {
      titleWatcher = new MutationObserver(() => report())
      titleWatcher.observe(title, { childList: true, characterData: true, subtree: true })
    }
    port = chrome.runtime.connect({ name: 'media' })
    port.onMessage.addListener(adjust)
    port.onDisconnect.addListener(() => {
      port = null
      lastSent = null
      if (playing.size && chrome.runtime?.id) reconnect = setTimeout(report, 5000)
    })
  }
  const media = playing.has(lastMedia) ? lastMedia : playing.values().next().value
  const state = {
    volume: Math.round(media.volume * (amplifiers.get(media)?.gain.value ?? 1) * 100),
    muted: [...playing].every(item => item.muted),
    unavailable,
    revision,
    title: document.title.slice(0, 140)
  }
  const message = JSON.stringify(state)
  if (message !== lastSent) {
    port.postMessage(state)
    lastSent = message
  }
}

function release(media) {
  if (!playing.delete(media)) return
  if (lastMedia === media) lastMedia = null
  if (playing.size) {
    report()
    return
  }
  clearTimeout(reconnect)
  titleWatcher?.disconnect()
  titleWatcher = null
  closeTimer = setTimeout(() => {
    port?.disconnect()
    port = null
    lastSent = null
  }, 1200)
}

function consider(media) {
  if (!(media instanceof HTMLMediaElement) || chrome.extension.inIncognitoContext) return
  const gain = amplifiers.get(media)
  if (gain && media.volume < 1) gain.gain.value = 1
  if (media.paused || media.ended || !media.isConnected) {
    release(media)
    return
  }
  if (!playing.has(media)) {
    if (media.muted || media.volume === 0) return
    playing.add(media)
    for (const event of ['pause', 'ended', 'emptied', 'abort']) {
      media.addEventListener(event, stopped)
    }
  }
  lastMedia = media
  report()
}

function stopped(event) {
  release(event.currentTarget)
}

for (const event of ['playing', 'volumechange']) {
  document.addEventListener(event, e => consider(e.target), true)
}
window.addEventListener('pagehide', () => {
  for (const media of playing) release(media)
  clearTimeout(closeTimer)
  port?.disconnect()
  port = null
  lastSent = null
})
window.addEventListener('pageshow', event => {
  if (event.persisted) document.querySelectorAll('audio,video').forEach(consider)
})
