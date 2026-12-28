(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // 1) Split headline characters & rolling links
  function splitChars(el, baseClass = 'w') {
    const text = el.textContent.trim();
    el.textContent = '';
    el.setAttribute('aria-label', text);
    let idx = 0;
    const words = text.split(/\s+/);
    words.forEach((word, wi) => {
      const wSpan = document.createElement('span');
      wSpan.className = baseClass;
      wSpan.setAttribute('aria-hidden', 'true');
      for (const ch of word) {
        const c = document.createElement('span');
        c.className = 'c';
        c.style.setProperty('--i', idx++);
        c.textContent = ch;
        wSpan.appendChild(c);
      }
      el.appendChild(wSpan);
      if (wi < words.length - 1) el.appendChild(document.createTextNode(' '));
    });
  }

  document.querySelectorAll('.split').forEach((el) => splitChars(el));
  document.querySelectorAll('.roll').forEach((el) => {
    const txt = el.textContent;
    el.textContent = '';
    el.setAttribute('aria-label', txt);
    [...txt].forEach((ch, i) => {
      const c = document.createElement('span');
      c.className = 'c';
      c.style.setProperty('--i', i);
      c.setAttribute('aria-hidden', 'true');
      c.textContent = ch;
      el.appendChild(c);
    });
  });

  // 2) Scroll reveal observer
  const revealTargets = document.querySelectorAll('.split, .fade');
  if (reduced || !('IntersectionObserver' in window)) {
    revealTargets.forEach((el) => el.classList.add('in'));
  } else {
    const io = new IntersectionObserver((entries) => {
      for (const e of entries) {
        if (e.isIntersecting) {
          e.target.classList.add('in');
          io.unobserve(e.target);
        }
      }
    }, { threshold: 0.04, rootMargin: '0px 0px -16px 0px' });
    revealTargets.forEach((el) => {
      if (el.getBoundingClientRect().top < innerHeight) {
        el.classList.add('in');
      } else {
        io.observe(el);
      }
    });
    // Immediately reveal hero above the fold
    document.querySelectorAll('.hero .split, .hero .fade').forEach((el) => el.classList.add('in'));
  }

  // 3) Floating pill navbar lift, section jumper & active section label
  const nav = document.getElementById('nav');
  const jump = document.getElementById('jump');
  const jumpBtn = document.getElementById('jump-btn');
  const jumpName = document.getElementById('jump-name');
  const heroStage = document.getElementById('hero-stage');

  function setJumpOpen(open) {
    jump.classList.toggle('open', open);
    jumpBtn.setAttribute('aria-expanded', String(open));
  }
  jumpBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setJumpOpen(!jump.classList.contains('open'));
  });
  document.addEventListener('click', (e) => {
    if (!jump.contains(e.target)) setJumpOpen(false);
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') setJumpOpen(false);
  });
  jump.querySelectorAll('a').forEach((a) => a.addEventListener('click', () => setJumpOpen(false)));

  let currentLabel = 'Sections';
  function updateJumpLabel(label) {
    if (label === currentLabel) return;
    currentLabel = label;
    const oldB = jumpName.querySelector('b');
    if (oldB) oldB.classList.add('out');
    setTimeout(() => {
      jumpName.innerHTML = '';
      const b = document.createElement('b');
      b.textContent = label;
      jumpName.appendChild(b);
    }, 130);
  }

  const sections = [...document.querySelectorAll('section[data-section]')];
  if ('IntersectionObserver' in window) {
    const secIo = new IntersectionObserver((entries) => {
      const visible = entries.filter((e) => e.isIntersecting).sort((a, b) => b.intersectionRatio - a.intersectionRatio);
      if (visible[0]) updateJumpLabel(visible[0].target.dataset.section);
    }, { threshold: [0.25, 0.55] });
    sections.forEach((s) => secIo.observe(s));
  }

  function onScroll() {
    const y = scrollY;
    nav.classList.toggle('lift', y > 24);
    if (!reduced && heroStage) {
      const p = Math.min(1, Math.max(0, y / (innerHeight * 0.9)));
      heroStage.style.setProperty('--p', p.toFixed(3));
    }
  }
  addEventListener('scroll', onScroll, { passive: true });
  onScroll();

  // 4) Hero preview reel switcher
  const reel = document.getElementById('hero-reel');
  const reelSlides = [...reel.querySelectorAll('.reel-slide')];
  const reelBtns = [...reel.querySelectorAll('[data-reel]')];
  let reelIdx = 0;
  let reelTimer;

  function showReel(i) {
    reelIdx = (i + reelSlides.length) % reelSlides.length;
    reelSlides.forEach((s, idx) => s.classList.toggle('on', idx === reelIdx));
    reelBtns.forEach((b, idx) => {
      const on = idx === reelIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  function startReel() {
    if (reduced) return;
    stopReel();
    reelTimer = setInterval(() => showReel(reelIdx + 1), 5600);
  }
  function stopReel() {
    clearInterval(reelTimer);
  }
  reelBtns.forEach((b) => b.addEventListener('click', () => {
    showReel(Number(b.dataset.reel));
    startReel();
  }));
  reel.addEventListener('mouseenter', stopReel);
  reel.addEventListener('mouseleave', startReel);
  startReel();

  // 5) 7 Looks horizontal scroll-snap track + drag + progress bar
  const track = document.getElementById('track');
  const slides = [...track.querySelectorAll('.slide')];
  const prog = document.getElementById('prog');
  const railCount = document.getElementById('rail-count');
  let lookIdx = 0;

  function syncLookUi() {
    const w = track.clientWidth || 1;
    lookIdx = Math.round(track.scrollLeft / w);
    lookIdx = Math.max(0, Math.min(slides.length - 1, lookIdx));
    slides.forEach((s, i) => s.classList.toggle('on', i === lookIdx));
    const pct = ((lookIdx + 1) / slides.length) * 100;
    prog.style.width = `${pct}%`;
    railCount.textContent = `${String(lookIdx + 1).padStart(2, '0')} / ${String(slides.length).padStart(2, '0')}`;
  }
  function goLook(delta) {
    const next = Math.max(0, Math.min(slides.length - 1, lookIdx + delta));
    track.scrollTo({ left: next * track.clientWidth, behavior: reduced ? 'auto' : 'smooth' });
  }
  track.addEventListener('scroll', () => requestAnimationFrame(syncLookUi), { passive: true });
  document.querySelectorAll('[data-go]').forEach((btn) =>
    btn.addEventListener('click', () => goLook(Number(btn.dataset.go)))
  );
  track.addEventListener('keydown', (e) => {
    if (e.key === 'ArrowRight') { e.preventDefault(); goLook(1); }
    if (e.key === 'ArrowLeft') { e.preventDefault(); goLook(-1); }
  });
  // Pointer drag scrolling
  let dragging = false, startX = 0, startScroll = 0;
  track.addEventListener('pointerdown', (e) => {
    dragging = true;
    startX = e.clientX;
    startScroll = track.scrollLeft;
    track.classList.add('drag');
  });
  addEventListener('pointermove', (e) => {
    if (!dragging) return;
    track.scrollLeft = startScroll - (e.clientX - startX);
  });
  addEventListener('pointerup', () => {
    if (!dragging) return;
    dragging = false;
    track.classList.remove('drag');
    const target = Math.round(track.scrollLeft / (track.clientWidth || 1));
    track.scrollTo({ left: target * track.clientWidth, behavior: reduced ? 'auto' : 'smooth' });
  });
  syncLookUi();

  // 6) Interactive Parts switcher with auto-advance bar
  const partsList = document.getElementById('parts-list');
  const partItems = [...partsList.querySelectorAll('li')];
  const partViews = [...document.querySelectorAll('.parts-stage .pv')];
  const partsCap = document.getElementById('parts-cap');
  let partIdx = 0;
  let partTimer;
  let partsPaused = reduced;

  function showPart(i, userClick = false) {
    partIdx = (i + partItems.length) % partItems.length;
    partItems.forEach((li, idx) => {
      const on = idx === partIdx;
      li.classList.toggle('on', on);
      li.querySelector('button').setAttribute('aria-pressed', String(on));
      if (on) {
        // Restart progress bar CSS animation cleanly
        const bar = li.querySelector('.pl-bar');
        if (bar && !partsPaused) {
          bar.style.animation = 'none';
          void bar.offsetWidth;
          bar.style.animation = '';
        }
        partsCap.textContent = li.querySelector('.pl-more p').textContent;
      }
    });
    partViews.forEach((v, idx) => v.classList.toggle('on', idx === partIdx));
    if (userClick) {
      partsPaused = true;
      partsList.classList.add('paused');
      clearInterval(partTimer);
    }
  }
  partItems.forEach((li) => {
    const btn = li.querySelector('button');
    btn.addEventListener('click', () => showPart(Number(btn.dataset.i), true));
  });
  if (!reduced) {
    partTimer = setInterval(() => {
      if (!partsPaused) showPart(partIdx + 1, false);
    }, 5200);
  } else {
    partsList.classList.add('paused');
  }

  // 7) Shortcuts floating preview image
  const keylist = document.getElementById('keylist');
  const peek = document.getElementById('peek');
  const peekImg = peek.querySelector('img');
  keylist.querySelectorAll('li[data-pic]').forEach((li) => {
    li.addEventListener('pointerenter', (e) => {
      if (e.pointerType !== 'mouse' || innerWidth <= 1024) return;
      peekImg.src = li.dataset.pic;
      peek.classList.add('on');
    });
    li.addEventListener('pointermove', (e) => {
      if (e.pointerType !== 'mouse') return;
      const x = Math.min(innerWidth - 320, e.clientX + 26);
      const y = Math.max(84, Math.min(innerHeight - 210, e.clientY - 94));
      peek.style.transform = `translate3d(${x}px, ${y}px, 0)`;
    });
    li.addEventListener('pointerleave', () => peek.classList.remove('on'));
  });

  // 8) Copy clone command
  const copyBtn = document.getElementById('copy-clone');
  const copyStatus = document.getElementById('copy-status');
  copyBtn?.addEventListener('click', async () => {
    const txt = copyBtn.dataset.copy;
    try {
      await navigator.clipboard.writeText(txt);
      copyStatus.textContent = 'Copied to clipboard.';
    } catch {
      copyStatus.textContent = txt;
    }
    setTimeout(() => { copyStatus.textContent = ''; }, 3000);
  });

  // 9) Back to top
  document.getElementById('back-top')?.addEventListener('click', (e) => {
    e.preventDefault();
    scrollTo({ top: 0, behavior: reduced ? 'auto' : 'smooth' });
  });
})();
