(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const finePointer = matchMedia('(hover: hover) and (pointer: fine)').matches;

  const looks = [
    {
      name: 'Material', code: 'Look 01 / 08', glow: 'rgba(134, 239, 172, 0.36)',
      desc: 'Soft sage palettes and rounded Avora Hub surfaces built for calm all-day focus.',
      bg: './assets/bg-material.jpg', img: './assets/look-material.png',
      k1: 'Corners', v1: 'Soft & round', k2: 'Visualizer', v2: 'Wavy line'
    },
    {
      name: 'Arcade', code: 'Look 02 / 08', glow: 'rgba(244, 114, 182, 0.38)',
      desc: 'Monospace typography, crisp offset shadows, and segmented pixel meters.',
      bg: './assets/bg-arcade.jpg', img: './assets/look-arcade.png',
      k1: 'Best for', v1: 'Playful desks', k2: 'Meters', v2: 'Segmented'
    },
    {
      name: 'Mica Quiet', code: 'Look 03 / 08', glow: 'rgba(147, 197, 253, 0.38)',
      desc: 'Muted slate surfaces designed to blend seamlessly next to Windows 11 chrome.',
      bg: './assets/bg-mica.jpg', img: './assets/look-mica.png',
      k1: 'Best for', v1: 'Daily work', k2: 'Finish', v2: 'Muted slate'
    },
    {
      name: 'Neo', code: 'Look 04 / 08', glow: 'rgba(251, 191, 36, 0.36)',
      desc: 'Bold dark outlines and punchy flat color blocks with electric accents.',
      bg: './assets/bg-neo.jpg', img: './assets/look-neo.png',
      k1: 'Best for', v1: 'Bold setups', k2: 'Type', v2: 'Monospace'
    },
    {
      name: 'Monochrome', code: 'Look 05 / 08', glow: 'rgba(239, 68, 68, 0.32)',
      desc: 'Pure OLED black, stark white typography, and one sharp signal accent.',
      bg: './assets/bg-mono.jpg', img: './assets/look-mono.png',
      k1: 'Best for', v1: 'OLED panels', k2: 'Finish', v2: 'True black'
    },
    {
      name: 'Matte', code: 'Look 06 / 08', glow: 'rgba(148, 163, 184, 0.36)',
      desc: 'Deep flat charcoal with calm blue and amber highlights and zero glare.',
      bg: './assets/bg-matte.jpg', img: './assets/look-matte.png',
      k1: 'Best for', v1: 'Dark setups', k2: 'Finish', v2: 'Flat matte'
    },
    {
      name: 'Liquid Glass', code: 'Look 07 / 08', glow: 'rgba(103, 232, 249, 0.42)',
      desc: 'Translucent frosted capsules with subtle specular sheen over your desktop.',
      bg: './assets/bg-glass.jpg', img: './assets/look-glass.png',
      k1: 'Finish', v1: 'Frosted glass', k2: 'Depth', v2: 'Translucent'
    },
    {
      name: 'Minecraft', code: 'Look 08 / 08', glow: 'rgba(74, 222, 128, 0.4)',
      desc: 'Overworld night grass-block cap, lime XP accents, and a Daylight Studio mode.',
      bg: './assets/bg-minecraft.jpg', img: './assets/look-minecraft.png',
      k1: 'Corners', v1: 'Pixel bevel', k2: 'Visualizer', v2: 'Lime XP bar'
    }
  ];

  const states = [
    { label: 'Collapsed pill & orbs', compact: true, src: './assets/part-compact.png', w: 696, h: 120, alt: 'Avora collapsed pill with frame-synced left and right companion orbs' },
    { label: 'Expanded Dashboard', compact: false, src: './assets/part-island.png', w: 1216, h: 604, alt: 'Avora expanded Dashboard in classic Nord Minimal theme' },
    { label: 'Air Quality & Sky', compact: false, src: './assets/part-aqi.png', w: 1216, h: 604, alt: 'Avora Air Quality tab showing live 24-hour PM2.5 bar chart' },
    { label: 'Tasks & 25m Focus', compact: false, src: './assets/part-tasks.png', w: 1216, h: 604, alt: 'Avora Tasks tab with clipboard capture and 25-minute Pomodoro timer' },
    { label: 'Volume & Brightness Mixer', compact: false, src: './assets/part-mixer.png', w: 1216, h: 604, alt: 'Avora Volume and Display Brightness interactive mixer sliders' },
    { label: 'Zero-Copy File Tray', compact: false, src: './assets/part-files.png', w: 1216, h: 604, alt: 'Avora zero-copy File Tray drop zone' }
  ];

  const taskbars = [
    { id: 'docklike', bg: './assets/bg-mica.jpg', name: 'DockLike', color: '#334155', desc: 'Clean floating dock spacing with crisp icon alignment and subtle border depth.' },
    { id: 'translucent', bg: './assets/bg-aurora.jpg', name: 'Translucent', color: '#64748b', desc: 'Light see-through bar that lets your desktop wallpaper softly tint through.' },
    { id: 'liquid-glass', bg: './assets/bg-glass.jpg', name: 'Liquid Glass', color: '#38bdf8', desc: 'Refractive frosted capsule styling with bright specular edge sheen.' },
    { id: 'rose-pine', bg: './assets/bg-silk.jpg', name: 'Ros\u00E9 Pine', color: '#ebbcba', desc: 'Warm low-contrast dusk tones inspired by the classic Ros\u00E9 Pine palette.' },
    { id: 'matter', bg: './assets/bg-material.jpg', name: 'Matter', color: '#0f766e', desc: 'Balanced soft-surface bar designed for minimal distraction across monitors.' },
    { id: 'macos', bg: './assets/bg-topo.jpg', name: 'macOS', color: '#94a3b8', desc: 'Centered floating dock tray paired with smooth icon hover magnification.' },
    { id: 'bubbles', bg: './assets/bg-neo.jpg', name: 'Bubbles', color: '#818cf8', desc: 'Playful individual circular icon capsules with generous spacing.' },
    { id: 'pills', bg: './assets/bg-arcade.jpg', name: 'Pills', color: '#14b8a6', desc: 'Grouped horizontal pill segments keeping pinned apps cleanly organized.' },
    { id: 'squircle', bg: './assets/bg-mica.jpg', name: 'Squircle', color: '#475569', desc: 'Soft continuous-curve rounded squares for modern cohesive geometry.' },
    { id: 'winxp', bg: './assets/bg-amber.jpg', name: 'WinXP', color: '#2563eb', desc: 'Nostalgic cobalt-and-green classic desktop bar reimagined cleanly.' },
    { id: 'winvista', bg: './assets/bg-glass.jpg', name: 'WinVista', color: '#0ea5e9', desc: 'Classic Aero glossy dark tint modernized for crisp HiDPI panels.' },
    { id: 'cleanslate', bg: './assets/bg-mono.jpg', name: 'CleanSlate', color: '#1e293b', desc: 'Flat minimal slate strip with zero clutter or visual noise.' },
    { id: 'plasma', bg: './assets/bg-matte.jpg', name: 'Plasma', color: '#6366f1', desc: 'Crisp bottom-edge active indicator inspired by KDE Plasma panels.' },
    { id: 'frosted-acrylic', bg: './assets/bg-silk.jpg', name: 'Frosted Acrylic', color: '#cbd5e1', desc: 'Soft satin translucent panel blending seamlessly with bright wallpapers.' },
    { id: 'windowglass', bg: './assets/bg-aurora.jpg', name: 'WindowGlass', color: '#7dd3fc', desc: 'Transparent glass tray framed with ultra-fine luminous edges.' },
    { id: 'minecraft', bg: './assets/bg-minecraft.jpg', name: 'Minecraft', color: '#5ea83a', desc: 'Blocky hotbar dock styled with stone bevels and a creeper badge.' }
  ];

  const modules = [
    {
      tag: '01 \u00B7 Media Overlay', title: 'Kinetic Lyrics',
      desc: 'Full-screen animated lyrics synced via LRCLIB with a live frequency visualizer tinted automatically to your playing track.',
      img: './assets/store-07-kinetic-lyrics.jpg', alt: 'Avora full-screen Kinetic lyrics overlay with progress scrubber',
      meta: ['Local cache', 'Live track tint']
    },
    {
      tag: '02 \u00B7 Core Surface', title: 'Dynamic Island & Orbs',
      desc: 'Frame-synced side orbs hug every expand and collapse frame. Click anywhere outside to retract cleanly without clutter.',
      img: './assets/store-10-compact-and-nord.jpg', alt: 'Avora compact companion orbs and expanded Nord Minimal Dash view',
      meta: ['< 60 MB idle RAM', 'Auto-hide Top']
    },
    {
      tag: '03 \u00B7 Window Physics', title: 'Fluid Funnel',
      desc: 'Hardware V-Sync 144Hz+ S-curve minimize, restore, and EaseOutCubic maximize with cross-DPI border trimming and capture guards.',
      img: './assets/fluid-funnel-v2.jpg', alt: 'Avora Studio warping smoothly into the floating Liquid Glass dock via Fluid Funnel',
      meta: ['144Hz+ V-Sync', 'Cross-DPI borderless']
    },
    {
      tag: '04 \u00B7 Control Center', title: 'Avora Hub',
      desc: 'Unique theme-matched control center layout for every Studio Look and Minimal theme — media, quick actions, vitals, and tasks in one floating hub.',
      img: './assets/store-03-avora-hub.jpg', alt: 'Avora Hub running in the Arcade theme layout',
      meta: ['Per-look UI/UX', 'Synced themes']
    },
    {
      tag: '05 \u00B7 Environment', title: 'Air Quality & Sky',
      desc: 'Live 24-hour PM2.5 bar chart from Open-Meteo (US, EU, or Indian scale) alongside sunrise, sunset, moon phase, and forecasts.',
      img: './assets/part-aqi.png', alt: 'Avora Air Quality tab showing AQI index and 24-hour PM2.5 chart',
      meta: ['Open-Meteo API', 'US / EU / IN scales']
    },
    {
      tag: '06 \u00B7 Productivity', title: 'Tasks & Focus',
      desc: 'Capture tasks straight from your clipboard and run a distraction-free 25-minute Pomodoro timer directly inside the Island.',
      img: './assets/part-tasks.png', alt: 'Avora Tasks tab with clipboard import and 25-minute Pomodoro timer',
      meta: ['Clipboard import', 'Local-only storage']
    },
    {
      tag: '07 \u00B7 Hardware Controls', title: 'Mixer & Brightness',
      desc: 'Interactive master audio output and display brightness sliders (CoreAudio + DDC/CI / WMI) without opening Windows Settings.',
      img: './assets/store-09-mixer.jpg', alt: 'Avora Mixer tab with Master Output and Display Brightness sliders',
      meta: ['DDC/CI & WMI', 'Quick mute']
    },
    {
      tag: '08 \u00B7 File Shelf', title: 'Zero-Copy File Tray',
      desc: 'Drag any file onto the Island to keep it within reach. Paths are referenced only — Avora never duplicates or moves your files.',
      img: './assets/part-files.png', alt: 'Avora File Tray drop zone noting paths are referenced only',
      meta: ['Zero disk copies', 'Drag in & out']
    },
    {
      tag: '09 \u00B7 Visuals', title: '4K & Theme Wallpapers',
      desc: 'Apply 12 classic 3840\u00D72160 wallpapers locally across 5 calm genres plus all 15 built-in matching theme wallpapers.',
      img: './assets/store-04-wallpapers.jpg', alt: 'Avora 4K Wallpaper Studio gallery with 12 classic minimal wallpapers',
      meta: ['12 classic 4K', '15 theme wallpapers']
    },
    {
      tag: '10 \u00B7 Special Edition', title: 'Minecraft Daylight',
      desc: 'Voxel-beveled dark Overworld grass-block Island paired with the bright Daylight Studio theme and creeper-badge hotbar taskbar.',
      img: './assets/store-06-minecraft-daylight.jpg', alt: 'Avora Studio in Minecraft Daylight theme',
      meta: ['16th taskbar theme', 'Dark + Daylight']
    }
  ];

  // Utility: crossfade image gently without layout shift (cancel prior timer on rapid clicks)
  const swapTimers = new WeakMap();
  function swapImage(img, src, alt, w, h) {
    if (!img) return;
    const prev = swapTimers.get(img);
    if (prev) clearTimeout(prev);
    if (reduced) {
      img.src = src;
      img.alt = alt;
      if (w && h) { img.width = w; img.height = h; }
      return;
    }
    img.style.opacity = '0.25';
    const timer = setTimeout(() => {
      img.src = src;
      img.alt = alt;
      if (w && h) { img.width = w; img.height = h; }
      img.style.opacity = '1';
      swapTimers.delete(img);
    }, 90);
    swapTimers.set(img, timer);
  }

  // Utility: keyboard arrow navigation for tablists
  function bindArrowNav(items, getCurrent, select) {
    items.forEach((btn) => {
      btn.addEventListener('keydown', (e) => {
        const idx = getCurrent();
        if (e.key === 'ArrowRight' || e.key === 'ArrowDown') {
          e.preventDefault();
          const next = (idx + 1) % items.length;
          select(next);
          items[next].focus();
        } else if (e.key === 'ArrowLeft' || e.key === 'ArrowUp') {
          e.preventDefault();
          const prev = (idx - 1 + items.length) % items.length;
          select(prev);
          items[prev].focus();
        }
      });
    });
  }

  // Mobile nav drawer
  const menuBtn = document.getElementById('menu-toggle');
  const navLinks = document.getElementById('nav-links');
  menuBtn?.addEventListener('click', (e) => {
    e.stopPropagation();
    const open = navLinks.classList.toggle('open');
    menuBtn.setAttribute('aria-expanded', String(open));
  });
  document.addEventListener('click', (e) => {
    if (navLinks && menuBtn && !navLinks.contains(e.target) && !menuBtn.contains(e.target)) {
      navLinks.classList.remove('open');
      menuBtn.setAttribute('aria-expanded', 'false');
    }
  });
  navLinks?.querySelectorAll('a').forEach((a) => a.addEventListener('click', () => {
    navLinks.classList.remove('open');
    menuBtn?.setAttribute('aria-expanded', 'false');
  }));

  // Active nav scroll-spy + sliding shared-element pill indicator
  const navIndicator = document.getElementById('nav-indicator');
  const navAnchors = [...document.querySelectorAll('.nav-links a[href^="#"]')];
  function moveNavIndicator(target) {
    if (!navIndicator || !target || !navLinks || getComputedStyle(navIndicator).display === 'none') return;
    const pRect = navLinks.getBoundingClientRect();
    const tRect = target.getBoundingClientRect();
    if (!tRect.width) return;
    navIndicator.style.opacity = '1';
    navIndicator.style.width = `${tRect.width}px`;
    navIndicator.style.transform = `translate3d(${(tRect.left - pRect.left).toFixed(1)}px, 0, 0)`;
  }
  const spySections = navAnchors
    .map((a) => document.querySelector(a.getAttribute('href')))
    .filter(Boolean);
  if ('IntersectionObserver' in window && spySections.length) {
    const spy = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          const id = '#' + entry.target.id;
          navAnchors.forEach((a) => {
            const on = a.getAttribute('href') === id;
            a.classList.toggle('active', on);
            if (on) moveNavIndicator(a);
          });
        }
      }
    }, { rootMargin: '-38% 0px -54% 0px' });
    spySections.forEach((sec) => spy.observe(sec));
    addEventListener('resize', () => {
      const active = navAnchors.find((a) => a.classList.contains('active'));
      if (active) moveNavIndicator(active);
    }, { passive: true });
  }

  // Scroll choreography: give each section its own entrance direction & stagger
  if (!reduced && 'IntersectionObserver' in window) {
    document.documentElement.classList.add('motion-ready');

    const assignAnim = (selector, cls, delay = 0) => {
      document.querySelectorAll(selector).forEach((el) => {
        el.classList.remove('reveal');
        el.classList.add('m-anim', cls);
        if (delay) el.style.setProperty('--d', String(delay));
      });
    };

    const assignStagger = (parentSel, childSel, { sx = '0px', sy = '18px', ss = '0.96', step = '46ms', altX = false } = {}) => {
      document.querySelectorAll(parentSel).forEach((parent) => {
        const items = parent.querySelectorAll(childSel);
        items.forEach((child, idx) => {
          child.classList.add('m-stagger');
          child.style.setProperty('--i', String(idx));
          child.style.setProperty('--sx', altX ? (idx % 2 === 0 ? '-18px' : '18px') : sx);
          child.style.setProperty('--sy', sy);
          child.style.setProperty('--ss', ss);
          child.style.setProperty('--step', step);
        });
      });
    };

    // Section headers drop gently from top (echoing the Dynamic Island bezel)
    assignAnim('.section-head', 'reveal-drop');

    // 02 Showcase: stage slides from left, controls from right; 15 tabs ripple across
    assignAnim('.showcase-wrap .showcase-stage', 'reveal-left');
    assignAnim('.showcase-wrap .showcase-side', 'reveal-right', 1);
    document.querySelector('.showcase-wrap')?.classList.remove('reveal');
    assignStagger('.tabs-ribbon', '.tab-chip', { sx: '-16px', sy: '0px', ss: '0.95', step: '32ms' });

    // 03 Features & 06 Studio: split-open from left & right in mirror order
    document.querySelectorAll('.feat-row').forEach((row) => {
      row.classList.remove('reveal');
      const media = row.querySelector('.feat-media');
      const copy = row.querySelector('.feat-copy');
      const isRev = row.classList.contains('reverse');
      if (media) media.classList.add('m-anim', isRev ? 'reveal-right' : 'reveal-left');
      if (copy) {
        copy.classList.add('m-anim', isRev ? 'reveal-left' : 'reveal-right');
        copy.style.setProperty('--d', '1');
      }
    });

    // Minecraft Spotlight: calm zoom settle + inner preview drift
    assignAnim('.mc-card', 'reveal-zoom');

    // 04 Studio Looks: stage from left, 8 look tiles cascade from right
    document.querySelector('.looks-layout')?.classList.remove('reveal');
    assignAnim('.look-stage', 'reveal-left');
    assignAnim('#look-grid', 'reveal-right', 1);
    assignStagger('#look-grid', '.look-tile', { sx: '24px', sy: '10px', ss: '0.94', step: '48ms' });

    // Minimal Themes: soft blur-to-sharp + 8 swatch domino wave
    assignAnim('.minimal-box', 'reveal-blur');
    assignStagger('.swatch-grid', '.swatch', { sx: '0px', sy: '16px', ss: '0.92', step: '44ms' });

    // 05 Module Explorer: tab strip drops down, panel tilts smoothly upright
    assignAnim('.mod-tabs', 'reveal-drop');
    assignAnim('.mod-panel', 'reveal-tilt', 1);

    // 06 Studio capabilities: subtle upward wave
    assignStagger('.studio-caps', '.cap-item', { sx: '0px', sy: '22px', ss: '0.95', step: '65ms' });

    // 07 Wallpapers: cards fan in diagonally + full studio screenshot tilts in
    assignAnim('.wp-filters', 'reveal-left');
    assignStagger('#wp-grid', '.wp-card', { sy: '24px', ss: '0.94', step: '55ms', altX: true });
    assignAnim('#wallpapers .media-flush', 'reveal-tilt');

    // 08 Shortcuts: left/right cards + alternating keycap rows
    document.querySelector('.keys-grid')?.classList.remove('reveal');
    document.querySelectorAll('.keys-grid > *').forEach((card, idx) => {
      card.classList.add('m-anim', idx === 0 ? 'reveal-left' : 'reveal-right');
      card.style.setProperty('--d', String(idx));
    });
    assignStagger('.keys-grid', '.key-row', { sy: '0px', ss: '0.98', step: '42ms', altX: true });

    // 09 Privacy & Performance: calm alternating cards
    assignStagger('.trust-grid', '.trust-item', { sy: '20px', ss: '0.95', step: '52ms', altX: true });

    // 10 Download: panel zooms softly in; 3 steps march in from right
    assignAnim('.dl-panel', 'reveal-zoom');
    assignStagger('.dl-steps', '.dl-step', { sx: '36px', sy: '0px', ss: '0.96', step: '85ms' });

    // Observe all animated targets (including elements inside wrappers that dropped .reveal)
    const targets = document.querySelectorAll('.reveal, .m-anim');
    const io = new IntersectionObserver((entries) => {
      for (const e of entries) {
        if (e.isIntersecting) {
          e.target.classList.add('in');
          io.unobserve(e.target);
        }
      }
    }, { threshold: 0.12, rootMargin: '0px 0px -36px 0px' });

    targets.forEach((el) => {
      const rect = el.getBoundingClientRect();
      if (rect.top < innerHeight * 0.96 || rect.bottom < 0) el.classList.add('in');
      else io.observe(el);
    });

    // Subtle scroll progress bar + layered hero parallax + sticky storytelling + swatch drift (single rAF loop)
    const progressEl = document.getElementById('scroll-progress');
    const rootStyle = document.documentElement.style;
    const storyShell = document.getElementById('story-shell');
    const storyImgs = [...document.querySelectorAll('.story-img')];
    const storyChapters = [...document.querySelectorAll('.story-chapter')];
    const storyDots = [...document.querySelectorAll('.story-dot')];
    const storyCounter = document.getElementById('story-counter');
    const storyProgBar = document.getElementById('story-progress');
    const swatchGrid = document.querySelector('.swatch-grid');
    let activeStoryIdx = 0;

    function setStoryChapter(idx) {
      const clamped = Math.max(0, Math.min(storyChapters.length - 1, idx));
      if (clamped === activeStoryIdx && storyCounter?.textContent?.startsWith(String(clamped + 1).padStart(2, '0'))) return;
      activeStoryIdx = clamped;
      storyImgs.forEach((im, i) => im.classList.toggle('is-active', i === clamped));
      storyChapters.forEach((ch, i) => ch.classList.toggle('is-active', i === clamped));
      storyDots.forEach((dt, i) => {
        const on = i === clamped;
        dt.classList.toggle('on', on);
        dt.setAttribute('aria-selected', String(on));
      });
      if (storyCounter) storyCounter.textContent = `${String(clamped + 1).padStart(2, '0')} / ${String(storyChapters.length).padStart(2, '0')}`;
    }

    storyDots.forEach((dot) => {
      dot.addEventListener('click', () => {
        const idx = Number(dot.dataset.storyJump);
        const ch = storyChapters[idx];
        if (ch) {
          ch.scrollIntoView({ behavior: reduced ? 'auto' : 'smooth', block: 'center' });
          setStoryChapter(idx);
        }
      });
    });

    let ticking = false;
    function onScroll() {
      if (ticking) return;
      ticking = true;
      requestAnimationFrame(() => {
        const y = scrollY || 0;
        const maxScroll = Math.max(1, document.documentElement.scrollHeight - innerHeight);
        if (progressEl) progressEl.style.setProperty('--scroll-p', String(Math.min(1, y / maxScroll)));

        // Hero layered parallax depth (desktop only for rock-solid mobile scroll)
        if (innerWidth > 1024) {
          rootStyle.setProperty('--aura-y', `${Math.min(44, y * 0.08).toFixed(1)}px`);
          rootStyle.setProperty('--hero-y', `${Math.min(26, y * 0.045).toFixed(1)}px`);
          rootStyle.setProperty('--pill-y', `${Math.max(-18, -y * 0.04).toFixed(1)}px`);
          rootStyle.setProperty('--hero-scale', (1 - Math.min(0.045, y / 9000)).toFixed(4));
        }

        // Sticky Storytelling chapter & rail scrubbing
        if (storyShell && storyChapters.length && innerWidth > 1024) {
          const sRect = storyShell.getBoundingClientRect();
          const travel = Math.max(1, sRect.height - innerHeight * 0.65);
          const p = Math.max(0, Math.min(1, (-sRect.top + innerHeight * 0.18) / travel));
          if (storyProgBar) storyProgBar.style.setProperty('--story-p', Math.max(0.14, p).toFixed(3));
          const focusY = innerHeight * 0.48;
          let best = 0;
          let bestDist = Infinity;
          storyChapters.forEach((ch, i) => {
            const cr = ch.getBoundingClientRect();
            const d = Math.abs(cr.top + cr.height * 0.5 - focusY);
            if (d < bestDist) { bestDist = d; best = i; }
          });
          setStoryChapter(best);
        }

        // Minimal themes subtle horizontal scroll drift (desktop/tablet only)
        if (swatchGrid && innerWidth > 760) {
          const mr = swatchGrid.getBoundingClientRect();
          const mp = Math.max(-1, Math.min(1, (innerHeight * 0.5 - (mr.top + mr.height * 0.5)) / innerHeight));
          swatchGrid.style.setProperty('--swatch-x', `${(mp * 14).toFixed(1)}px`);
        }
        ticking = false;
      });
    }
    addEventListener('scroll', onScroll, { passive: true });
    onScroll();

    // Subtle 3D tilt & magnetic CTA micro-interactions (fine desktop pointers only)
    if (finePointer) {
      document.querySelectorAll('.tilt-stage').forEach((stage) => {
        stage.addEventListener('pointermove', (e) => {
          if (innerWidth <= 1024) return;
          const r = stage.getBoundingClientRect();
          const px = (e.clientX - r.left) / r.width - 0.5;
          const py = (e.clientY - r.top) / r.height - 0.5;
          stage.style.setProperty('--rx', `${(-py * 3.8).toFixed(2)}deg`);
          stage.style.setProperty('--ry', `${(px * 4.4).toFixed(2)}deg`);
        });
        stage.addEventListener('pointerleave', () => {
          stage.style.setProperty('--rx', '0deg');
          stage.style.setProperty('--ry', '0deg');
        });
      });

      document.querySelectorAll('.magnetic').forEach((btn) => {
        btn.addEventListener('pointermove', (e) => {
          if (innerWidth <= 1024) return;
          const r = btn.getBoundingClientRect();
          const dx = (e.clientX - (r.left + r.width * 0.5)) * 0.14;
          const dy = (e.clientY - (r.top + r.height * 0.5)) * 0.18;
          btn.style.setProperty('--mx', `${Math.max(-6, Math.min(6, dx)).toFixed(1)}px`);
          btn.style.setProperty('--my', `${Math.max(-4, Math.min(4, dy)).toFixed(1)}px`);
        });
        btn.addEventListener('pointerleave', () => {
          btn.style.setProperty('--mx', '0px');
          btn.style.setProperty('--my', '0px');
        });
      });
    }
  } else {
    document.querySelectorAll('.reveal').forEach((el) => el.classList.add('in'));
  }

  // Hero controlled Dynamic Island expand/collapse demo
  const heroStage = document.getElementById('hero-stage');
  heroStage?.addEventListener('animationend', () => heroStage.classList.remove('hero-m4'), { once: true });
  const heroPillBtn = document.getElementById('hero-island-toggle');
  const heroPillHint = document.getElementById('hero-pill-hint');
  heroPillBtn?.addEventListener('click', () => {
    const collapsed = heroStage?.classList.toggle('is-collapsed');
    heroPillBtn.setAttribute('aria-expanded', String(!collapsed));
    if (heroPillHint) heroPillHint.textContent = collapsed ? 'Click pill to expand' : 'Click pill to collapse';
  });

  // 01 Hero Look Switcher
  const heroBg = document.getElementById('hero-bg');
  const heroShot = document.getElementById('hero-shot');
  const heroTabs = [...document.querySelectorAll('.hero-tab')];
  let heroIdx = 0;

  function setHeroLook(i) {
    heroIdx = (i + looks.length) % looks.length;
    const lk = looks[heroIdx];
    swapImage(heroShot, lk.img, `Avora ${lk.name} Studio Look`);
    if (heroBg) heroBg.src = lk.bg;
    heroTabs.forEach((b, idx) => {
      const on = idx === heroIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  heroTabs.forEach((btn) => btn.addEventListener('click', () => setHeroLook(Number(btn.dataset.look))));
  bindArrowNav(heroTabs, () => heroIdx, setHeroLook);

  // 02 Product Showcase State Switcher + Expand/Collapse toggle
  const stateBtns = [...document.querySelectorAll('.state-btn')];
  const showcaseImg = document.getElementById('showcase-img');
  const showcaseModeLabel = document.getElementById('showcase-mode-label');
  const showcaseToggle = document.getElementById('showcase-toggle');
  let stateIdx = 0;

  function setState(i) {
    stateIdx = (i + states.length) % states.length;
    const st = states[stateIdx];
    swapImage(showcaseImg, st.src, st.alt, st.w, st.h);
    if (showcaseImg) showcaseImg.classList.toggle('is-compact', st.compact);
    if (showcaseModeLabel) showcaseModeLabel.textContent = st.label;
    if (showcaseToggle) {
      showcaseToggle.setAttribute('aria-pressed', String(!st.compact));
      showcaseToggle.textContent = st.compact ? 'Expand Dashboard' : 'Collapse to Pill';
    }
    stateBtns.forEach((b, idx) => {
      const on = idx === stateIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  stateBtns.forEach((btn) => btn.addEventListener('click', () => setState(Number(btn.dataset.state))));
  showcaseToggle?.addEventListener('click', () => setState(stateIdx === 0 ? 1 : 0));
  bindArrowNav(stateBtns, () => stateIdx, setState);

  // 03 Taskbar Themes Interactive Strip (all 16 themes)
  const tbPreview = document.getElementById('tb-preview');
  const tbPreviewBg = document.getElementById('tb-preview-bg');
  const tbPreviewLabel = document.getElementById('tb-preview-label');
  const tbChipsWrap = document.getElementById('tb-chips');
  const tbName = document.getElementById('tb-name');
  const tbDesc = document.getElementById('tb-desc');
  const tbIndex = document.getElementById('tb-index');
  let tbIdx = 0;
  const tbBtns = [];

  function setTaskbar(i) {
    tbIdx = (i + taskbars.length) % taskbars.length;
    const t = taskbars[tbIdx];
    if (tbPreview) tbPreview.dataset.tb = t.id;
    if (tbPreviewBg) tbPreviewBg.src = t.bg;
    if (tbPreviewLabel) tbPreviewLabel.textContent = `${t.name} \u00B7 Taskbar Preview`;
    if (tbName) tbName.textContent = t.name;
    if (tbDesc) tbDesc.textContent = t.desc;
    if (tbIndex) tbIndex.textContent = `${String(tbIdx + 1).padStart(2, '0')} / ${taskbars.length}`;
    tbBtns.forEach((b, idx) => {
      const on = idx === tbIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  if (tbChipsWrap) {
    taskbars.forEach((t, idx) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.role = 'tab';
      btn.className = idx === 0 ? 'tb-chip on' : 'tb-chip';
      btn.setAttribute('aria-selected', String(idx === 0));
      const dot = document.createElement('i');
      dot.style.background = t.color;
      btn.appendChild(dot);
      btn.appendChild(document.createTextNode(t.name));
      btn.addEventListener('click', () => setTaskbar(idx));
      tbChipsWrap.appendChild(btn);
      tbBtns.push(btn);
    });
    bindArrowNav(tbBtns, () => tbIdx, setTaskbar);
  }

  // 04 Studio Looks Inspector
  const lookStage = document.getElementById('look-stage');
  const lookBg = document.getElementById('look-bg');
  const lookImg = document.getElementById('look-img');
  const lookCode = document.getElementById('look-code');
  const lookTitle = document.getElementById('look-title');
  const lookDesc = document.getElementById('look-desc');
  const sk1 = document.getElementById('spec-k1');
  const sv1 = document.getElementById('spec-v1');
  const sk2 = document.getElementById('spec-k2');
  const sv2 = document.getElementById('spec-v2');
  const lookTiles = [...document.querySelectorAll('.look-tile')];
  let activeLook = 0;

  function setInspectorLook(i) {
    activeLook = (i + looks.length) % looks.length;
    const lk = looks[activeLook];
    if (lookBg) lookBg.src = lk.bg;
    if (lookStage && lk.glow) lookStage.style.setProperty('--look-glow', lk.glow);
    swapImage(lookImg, lk.img, `${lk.name} Studio Look preview`);
    if (lookCode) lookCode.textContent = lk.code;
    if (lookTitle) lookTitle.textContent = lk.name;
    if (lookDesc) lookDesc.textContent = lk.desc;
    if (sk1) sk1.textContent = lk.k1;
    if (sv1) sv1.textContent = lk.v1;
    if (sk2) sk2.textContent = lk.k2;
    if (sv2) sv2.textContent = lk.v2;
    lookTiles.forEach((t, idx) => {
      const on = idx === activeLook;
      t.classList.toggle('on', on);
      t.setAttribute('aria-selected', String(on));
    });
  }
  lookTiles.forEach((t) => t.addEventListener('click', () => setInspectorLook(Number(t.dataset.selectLook))));
  bindArrowNav(lookTiles, () => activeLook, setInspectorLook);
  document.getElementById('look-prev')?.addEventListener('click', () => setInspectorLook(activeLook - 1));
  document.getElementById('look-next')?.addEventListener('click', () => setInspectorLook(activeLook + 1));

  // 05 Module Explorer + Interactive Bento Gallery
  const modPanel = document.getElementById('mod-panel');
  const modBento = document.getElementById('mod-bento');
  const modTabs = [...document.querySelectorAll('.mod-tab')];
  const modImg = document.getElementById('mod-img');
  const modTag = document.getElementById('mod-tag');
  const modTitle = document.getElementById('mod-title');
  const modDesc = document.getElementById('mod-desc');
  const modMeta = document.getElementById('mod-meta');
  const bentoBtns = [];
  const wideMods = new Set([0, 1, 2, 3, 8, 9]); // 4+4+4+4 = 4 perfectly balanced rows, zero gaps or stretched cards
  const containMods = new Set([4, 5, 7]); // Transparent PNG module cutouts
  let modIdx = 0;

  function setModule(i, scrollToPanel = false) {
    modIdx = (i + modules.length) % modules.length;
    const m = modules[modIdx];
    swapImage(modImg, m.img, m.alt);
    if (modTag) modTag.textContent = m.tag;
    if (modTitle) modTitle.textContent = m.title;
    if (modDesc) modDesc.textContent = m.desc;
    if (modMeta) {
      modMeta.innerHTML = '';
      m.meta.forEach((lbl) => {
        const sp = document.createElement('span');
        sp.className = 'badge';
        sp.textContent = lbl;
        modMeta.appendChild(sp);
      });
    }
    modTabs.forEach((b, idx) => {
      const on = idx === modIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
    bentoBtns.forEach((b, idx) => {
      const on = idx === modIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-pressed', String(on));
    });
    if (scrollToPanel && modPanel) {
      modPanel.scrollIntoView({ behavior: reduced ? 'auto' : 'smooth', block: 'nearest' });
    }
  }
  modTabs.forEach((b) => b.addEventListener('click', () => setModule(Number(b.dataset.mod))));
  bindArrowNav(modTabs, () => modIdx, setModule);

  if (modBento) {
    modules.forEach((m, idx) => {
      const card = document.createElement('button');
      card.type = 'button';
      card.className = `bento-card${wideMods.has(idx) ? ' is-wide' : ''}${idx === 0 ? ' on' : ''}`;
      if (!reduced && 'IntersectionObserver' in window) {
        card.classList.add('m-stagger');
        card.style.setProperty('--i', String(idx));
        card.style.setProperty('--sy', '20px');
        card.style.setProperty('--ss', '0.94');
        card.style.setProperty('--step', '42ms');
      }
      card.setAttribute('aria-pressed', String(idx === 0));
      const thumb = document.createElement('div');
      thumb.className = `bento-thumb${containMods.has(idx) ? ' is-contain' : ''}`;
      const img = document.createElement('img');
      img.src = m.img;
      img.alt = '';
      img.loading = 'lazy';
      img.decoding = 'async';
      thumb.appendChild(img);
      const meta = document.createElement('div');
      meta.className = 'bento-meta';
      const title = document.createElement('b');
      title.textContent = m.title;
      const num = document.createElement('span');
      num.textContent = String(idx + 1).padStart(2, '0');
      meta.append(title, num);
      card.append(thumb, meta);
      card.addEventListener('click', () => setModule(idx, true));
      modBento.appendChild(card);
      bentoBtns.push(card);
    });
  }

  // 07 Wallpaper Genre Filter + Horizontal Cinema Controls & Parallax
  const wpTrack = document.getElementById('wp-grid');
  const wpFilters = [...document.querySelectorAll('.wp-filter')];
  const wpCards = [...document.querySelectorAll('.wp-card')];
  const wpImgs = wpCards.map((c) => c.querySelector('img')).filter(Boolean);
  let wpIdx = 0;

  function setWpFilter(i) {
    wpIdx = (i + wpFilters.length) % wpFilters.length;
    const genre = wpFilters[wpIdx].dataset.wp;
    wpFilters.forEach((b, idx) => {
      const on = idx === wpIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
    wpCards.forEach((card) => {
      card.hidden = genre !== 'All' && card.dataset.genre !== genre;
    });
    if (wpTrack) wpTrack.scrollTo({ left: 0, behavior: reduced ? 'auto' : 'smooth' });
  }
  wpFilters.forEach((b, idx) => b.addEventListener('click', () => setWpFilter(idx)));
  bindArrowNav(wpFilters, () => wpIdx, setWpFilter);
  document.getElementById('wp-prev')?.addEventListener('click', () => wpTrack?.scrollBy({ left: -440, behavior: reduced ? 'auto' : 'smooth' }));
  document.getElementById('wp-next')?.addEventListener('click', () => wpTrack?.scrollBy({ left: 440, behavior: reduced ? 'auto' : 'smooth' }));

  if (wpTrack && !reduced) {
    let wpTick = false;
    wpTrack.addEventListener('scroll', () => {
      if (wpTick) return;
      wpTick = true;
      requestAnimationFrame(() => {
        const max = Math.max(1, wpTrack.scrollWidth - wpTrack.clientWidth);
        const shift = ((wpTrack.scrollLeft / max) - 0.5) * 26;
        wpImgs.forEach((im) => im.style.setProperty('--wp-px', `${shift.toFixed(1)}px`));
        wpTick = false;
      });
    }, { passive: true });
  }

  // Copy clone command buttons
  function bindCopy(btnId, statusId) {
    const btn = document.getElementById(btnId);
    const st = document.getElementById(statusId);
    btn?.addEventListener('click', async () => {
      const txt = btn.dataset.copy;
      try {
        await navigator.clipboard.writeText(txt);
        st.textContent = 'Copied: ' + txt;
      } catch {
        st.textContent = txt;
      }
      setTimeout(() => { st.textContent = ''; }, 3200);
    });
  }
  bindCopy('dl-copy-btn', 'dl-copy-status');
})();
