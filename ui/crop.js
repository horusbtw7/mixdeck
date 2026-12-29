(() => {
  const W = 1200, H = 675
  const clamp = (n, min, max) => Math.min(max, Math.max(min, n))

  // Also works in a standalone preview without the app's icon helper.
  function icon(name, size = 16) {
    if (window.icon && name !== 'Focus') return window.icon(name, size)
    const paths = {
      Camera: 'M3 6h4l2-3h6l2 3h4a1 1 0 0 1 1 1v12a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a1 1 0 0 1 1-1ZM16 13a4 4 0 1 1-8 0 4 4 0 1 1 8 0',
      Minus: 'M5 12h14',
      Plus: 'M5 12h14M12 5v14',
      Focus: 'M3 8V5q0-2 2-2h3m8 0h3q2 0 2 2v3m0 8v3q0 2-2 2h-3m-8 0H5q-2 0-2-2v-3M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
      Trash2: 'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7'
    }
    return `<svg style="--size:${size}px" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${paths[name]}"/></svg>`
  }

  window.makeCrop = function makeCrop(host, initialURL) {
    const root = document.createElement('div')
    root.className = 'rw-crop'
    root.innerHTML = `
      <input type="file" accept="image/png,image/jpeg,image/webp" hidden>
      <div class="rw-crop-frame">
        <button type="button" class="rw-crop-pick">
          <span>${icon('Camera', 22)}</span>
          <strong>Choose image</strong>
          <small>Drop or paste a PNG, JPG or WebP</small>
        </button>
        <div class="rw-crop-art" hidden></div>
      </div>
      <div class="rw-crop-bar" hidden>
        <div class="rw-crop-tools">
          <button type="button" title="Zoom out">${icon('Minus')}</button>
          <input type="range" min="100" max="500" step="1" value="100" aria-label="Zoom">
          <button type="button" title="Zoom in">${icon('Plus')}</button>
          <button type="button" title="Center crop">${icon('Focus', 17)}</button>
        </div>
        <button type="button" class="rw-crop-change">${icon('Camera')}Change</button>
        <button type="button" title="Remove cover and use monogram">${icon('Trash2')}</button>
      </div>
      <div class="rw-crop-error" role="status"></div>`
    host.replaceChildren(root)

    const [file, range] = root.querySelectorAll('input')
    const [pick, minus, plus, center, change, remove] = root.querySelectorAll('button')
    for (const button of [minus, plus, center, remove]) {
      button.setAttribute('aria-label', button.title)
    }
    const art = root.querySelector('.rw-crop-art')
    const bar = root.querySelector('.rw-crop-bar')
    const controls = root.querySelector('.rw-crop-tools')
    const error = root.querySelector('.rw-crop-error')
    const events = new AbortController()
    const on = (target, type, handler, options) =>
      target.addEventListener(type, handler, { ...options, signal: events.signal })

    let image, pending, drag, crop
    let emptyValue, zoom = 100
    let original

    // Keep the crop in source pixels so dialog size and display scaling never
    // affect the exported framing. The preview is the inverse mapping.
    function render(x, y) {
      const w = image.naturalWidth, h = image.naturalHeight
      const scale = Math.min(w / W, h / H) * 100 / zoom
      const width = W * scale, height = H * scale
      x = clamp(x ?? (w - width) / 2, 0, Math.max(0, w - width))
      y = clamp(y ?? (h - height) / 2, 0, Math.max(0, h - height))
      crop = { x, y, width, height }
      Object.assign(image.style, {
        width: w / width * 100 + '%', height: h / height * 100 + '%',
        left: -x / width * 100 + '%', top: -y / height * 100 + '%'
      })
      range.value = zoom
      range.setAttribute('aria-valuetext', zoom + '%')
      range.style.setProperty('--fill', (zoom - 100) / 4 + '%')
      minus.disabled = zoom === 100
      plus.disabled = zoom === 500
      art.classList.toggle('can-pan', !controls.hidden && (width < w || height < h))
    }

    function magnify(next, u = .5, v = .5) {
      next = clamp(Math.round(next), 100, 500)
      const delta = 1 - zoom / next
      zoom = next
      render(crop.x + u * crop.width * delta, crop.y + v * crop.height * delta)
    }

    function endDrag() {
      if (drag && art.hasPointerCapture(drag.id)) art.releasePointerCapture(drag.id)
      drag = null
      art.classList.remove('is-panning')
    }

    // A saved cover can display even when the protocol disallows canvas readback.
    function readable(img) {
      const canvas = document.createElement('canvas')
      canvas.width = canvas.height = 1
      const ctx = canvas.getContext('2d')
      ctx.drawImage(img, 0, 0, 1, 1)
      try {
        ctx.getImageData(0, 0, 1, 1)
        return true
      } catch {
        return false
      }
    }

    function show(img, saved) {
      endDrag()
      image = img
      zoom = 100
      pick.hidden = !!img
      art.hidden = !img
      bar.hidden = !img && !saved
      controls.hidden = !img || (saved && !readable(img))
      art.tabIndex = controls.hidden ? -1 : 0
      art.classList.remove('can-pan')
      art.title = controls.hidden ? '' : 'Drag to move · Scroll to zoom'
      art.replaceChildren()
      if (img) {
        art.append(img)
        render()
      }
      original = saved && img ? crop : null
    }

    function cancelLoad() {
      if (!pending) return
      const img = pending
      pending = null
      img.removeAttribute('src')
    }

    async function load(src, saved) {
      cancelLoad()
      error.textContent = ''
      const img = pending = new Image()
      if(saved) img.crossOrigin='anonymous'
      img.alt = 'Folder cover'
      img.draggable = false
      img.src = src
      try {
        await img.decode()
        if (pending !== img) return
      } catch {
        if (img !== pending) return
        error.textContent = saved ? 'Cover unavailable.' : 'Couldn’t open this image.'
        if (saved) show(null, true)
        return
      } finally {
        if (!saved) URL.revokeObjectURL(src)
        if (img === pending) pending = null
      }
      show(img, saved)
    }

    function accept(files) {
      const next = Array.from(files).find(f => /^image\/(png|jpeg|webp)$/i.test(f.type) ||
        (!f.type && /\.(png|jpe?g|webp)$/i.test(f.name)))
      if (next) load(URL.createObjectURL(next), false)
      else error.textContent = 'Choose a PNG, JPG or WebP.'
    }

    on(pick, 'click', () => file.click())
    on(change, 'click', () => file.click())
    on(file, 'change', () => {
      if (file.files.length) accept(file.files)
      file.value = ''
    })
    on(remove, 'click', () => {
      cancelLoad()
      emptyValue = null
      error.textContent = ''
      show(null, false)
      pick.focus({ preventScroll: true })
    })

    on(document, 'paste', e => {
      if (e.defaultPrevented || !e.clipboardData?.files.length || !root.checkVisibility()) return
      const dialog = document.querySelector('dialog:modal')
      if (dialog && !dialog.contains(root)) return
      e.preventDefault()
      accept(e.clipboardData.files)
    })
    on(host, 'dragover', e => {
      if (!e.dataTransfer.types.includes('Files')) return
      e.preventDefault()
      e.stopPropagation()
      e.dataTransfer.dropEffect = 'copy'
      root.classList.add('is-over')
    })
    on(host, 'dragleave', e => {
      if (!host.contains(e.relatedTarget)) root.classList.remove('is-over')
    })
    on(host, 'drop', e => {
      e.preventDefault()
      root.classList.remove('is-over')
      e.stopPropagation()
      accept(e.dataTransfer.files)
    })

    on(minus, 'click', () => magnify(zoom - 10))
    on(plus, 'click', () => magnify(zoom + 10))
    on(center, 'click', () => render())
    on(range, 'input', () => magnify(range.valueAsNumber))
    on(art, 'wheel', e => {
      if (controls.hidden || !e.deltaY) return
      e.preventDefault()
      const rect = art.getBoundingClientRect()
      const dy = e.deltaY * (e.deltaMode ? 16 : 1)
      const amount = zoom * Math.expm1(-clamp(dy, -200, 200) * .0015)
      magnify(zoom + (Math.abs(amount) < 1 ? Math.sign(amount) : amount),
        (e.clientX - rect.left) / rect.width, (e.clientY - rect.top) / rect.height)
    }, { passive: false })
    on(art, 'pointerdown', e => {
      if (controls.hidden || !art.classList.contains('can-pan') || e.button !== 0 || drag) return
      art.setPointerCapture(e.pointerId)
      drag = { id: e.pointerId, x: e.clientX, y: e.clientY }
      art.classList.add('is-panning')
    })
    on(art, 'pointermove', e => {
      if (e.pointerId !== drag?.id) return
      const rect = art.getBoundingClientRect()
      render(crop.x - (e.clientX - drag.x) * crop.width / rect.width,
        crop.y - (e.clientY - drag.y) * crop.height / rect.height)
      drag.x = e.clientX
      drag.y = e.clientY
    })
    on(art, 'lostpointercapture', endDrag)
    on(art, 'keydown', e => {
      if (controls.hidden) return
      const step = crop.width * (e.shiftKey ? .1 : .01)
      switch (e.key) {
        case 'ArrowLeft': render(crop.x + step, crop.y); break
        case 'ArrowRight': render(crop.x - step, crop.y); break
        case 'ArrowUp': render(crop.x, crop.y + step); break
        case 'ArrowDown': render(crop.x, crop.y - step); break
        case 'Home': render(); break
        default: return
      }
      e.preventDefault()
    })

    if (initialURL) {
      pick.hidden = true
      load(initialURL, true)
    }

    return {
      value() {
        if (!image) return emptyValue
        if (original && zoom === 100 && Math.abs(crop.x - original.x) < 1e-6 &&
            Math.abs(crop.y - original.y) < 1e-6) return undefined
        const canvas = document.createElement('canvas')
        canvas.width = W
        canvas.height = H
        const ctx = canvas.getContext('2d')
        ctx.fillStyle = '#191a1c'
        ctx.fillRect(0, 0, W, H)
        ctx.imageSmoothingQuality = 'high'
        ctx.drawImage(image, crop.x, crop.y, crop.width, crop.height, 0, 0, W, H)
        return canvas.toDataURL('image/jpeg', .93)
      },
      destroy() {
        events.abort()
        cancelLoad()
        endDrag()
        image = null
        root.remove()
      }
    }
  }
})()

