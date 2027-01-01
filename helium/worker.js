const frames = new Map()
let host
let retry
let attempts = 0

function publish() {
  const tabs = new Map()
  for (const [port, state] of frames) {
    if (!state) continue
    const id = port.sender.tab.id
    const entry = tabs.get(id)
    if (!entry || port.sender.frameId === 0) tabs.set(id, { id, ...state })
  }
  if (!tabs.size) {
    clearTimeout(retry)
    retry = null
    attempts = 0
    host?.disconnect()
    host = null
    return
  }
  if (retry) return
  if (!host) {
    const native = chrome.runtime.connectNative('app.volumemixer.helium')
    host = native
    native.onMessage.addListener(command => {
      if (command.ready) {
        attempts = 0
        return
      }
      for (const port of frames.keys()) {
        if (port.sender.tab.id === command.id) port.postMessage(command)
      }
    })
    native.onDisconnect.addListener(() => {
      void chrome.runtime.lastError
      if (host !== native) return
      host = null
      if (frames.size && attempts < 3) {
        retry = setTimeout(() => {
          retry = null
          publish()
        }, [1200, 4000, 12000][attempts++])
      }
    })
  }
  host.postMessage({ tabs: [...tabs.values()] })
}

chrome.runtime.onConnect.addListener(port => {
  if (port.name !== 'media' || !port.sender.tab || port.sender.tab.incognito) return
  frames.set(port, null)
  port.onMessage.addListener(message => {
    frames.set(port, {
      title: ((port.sender.frameId ? port.sender.tab.title : '') || message.title || 'Helium').slice(0, 140),
      volume: message.volume,
      revision: message.revision,
      unavailable: message.unavailable,
      muted: message.muted
    })
    publish()
  })
  port.onDisconnect.addListener(() => {
    frames.delete(port)
    publish()
  })
})

chrome.action.onClicked.addListener(() => {
  clearTimeout(retry)
  retry = null
  attempts = 0
  publish()
})

chrome.tabs.onUpdated.addListener((id, change) => {
  if (!change.title) return
  let changed = false
  for (const [port, state] of frames) {
    if (state && port.sender.tab.id === id) {
      state.title = change.title.slice(0, 140)
      changed = true
    }
  }
  if (changed) publish()
})
