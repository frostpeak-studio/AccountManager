import { api } from './api.js?v=1';
import {
  LANG_STORAGE_KEY,
  SUPPORTED_LANGUAGES,
  resolveInitialLanguage,
  t as translate
} from './i18n.js?v=1';

const appRoot = document.getElementById('app');
const modalRoot = document.getElementById('modal-root');

const NAV_ITEMS = [
  { id: 'home', path: '/home', key: 'navHome' },
  { id: 'style', path: '/style', key: 'navStyle' },
  { id: 'email', path: '/email', key: 'navEmail' },
  { id: 'policy', path: '/policy', key: 'navPolicy' },
  { id: 'oauth', path: '/oauth', key: 'navOAuth' },
  { id: 'accounts', path: '/accounts', key: 'navAccounts' },
  { id: 'config', path: '/config', key: 'navConfig' }
];

function resolveRouteFromPath(pathname) {
  const clean = (pathname || '/').replace(/\/+$/, '') || '/';
  const match = NAV_ITEMS.find((item) => item.path === clean);
  return match ? match.id : 'home';
}

const NAV_ICONS = {
  home: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 10.5 12 3l9 7.5"/><path d="M5 9.5V20a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V9.5"/></svg>`,
  style: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="13.5" cy="6.5" r=".5" fill="currentColor"/><circle cx="17.5" cy="10.5" r=".5" fill="currentColor"/><circle cx="8.5" cy="7.5" r=".5" fill="currentColor"/><circle cx="6.5" cy="12.5" r=".5" fill="currentColor"/><path d="M12 2C6.5 2 2 6.5 2 12s4.5 10 10 10c.926 0 1.648-.746 1.648-1.688 0-.437-.18-.835-.437-1.125-.29-.289-.438-.652-.438-1.125a1.64 1.64 0 0 1 1.668-1.668h1.996c3.051 0 5.555-2.503 5.555-5.554C21.965 6.012 17.461 2 12 2z"/></svg>`,
  email: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="4" width="20" height="16" rx="2"/><path d="m22 7-10 6L2 7"/></svg>`,
  policy: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="16" y1="13" x2="8" y2="13"/><line x1="16" y1="17" x2="8" y2="17"/></svg>`,
  oauth: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="11" width="18" height="11" rx="2"/><path d="M7 11V7a5 5 0 0 1 10 0v4"/></svg>`,
  accounts: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>`,
  config: `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>`
};

function getSidebarMode() {
  if (window.innerWidth < 560) return 'drawer';
  if (window.innerWidth < 960) return 'rail';
  return 'wide';
}

const initialSidebarMode = getSidebarMode();

const state = {
  lang: resolveInitialLanguage(),
  brandName: document.querySelector('meta[name="fp-brand"]')?.content || 'FrostPeak',
  authChecked: false,
  hasUsers: true,
  oauthError: new URLSearchParams(window.location.search).get('oauth_error'),
  user: null,
  activeTab: resolveRouteFromPath(window.location.pathname),
  sidebarOpen: false,
  sidebarExpanded: initialSidebarMode === 'wide',
  lastSidebarMode: initialSidebarMode,
  langMenuOpen: false,
  accountMenuOpen: false,

  status: null,
  styleData: null,
  emailData: null,
  policyData: null,
  policyLang: 'en-US',
  oauthEndpoints: null,
  oauthApps: [],
  oauthSearch: '',
  users: [],
  userSearch: '',
  networkConfig: null,

  tabStatus: {},
  faviconVersion: Date.now(),
  lastAnimatedViewKey: null
};

function t(key, ...args) {
  return translate(state.lang, key, ...args);
}

function esc(val) {
  return String(val ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function setTabStatus(tab, message, isError = false) {
  state.tabStatus[tab] = message ? { message, isError } : null;
  const el = document.querySelector(`[data-tab-status="${tab}"]`);
  if (el) {
    el.textContent = message || '';
    el.className = `adm-status-inline ${isError ? 'err' : 'ok'}`;
  }
}

function toPickerHex(cssColor) {
  const m = /^#([0-9a-fA-F]{6})/.exec((cssColor || '').trim());
  if (m) return `#${m[1]}`;
  const m3 = /^#([0-9a-fA-F])([0-9a-fA-F])([0-9a-fA-F])$/.exec((cssColor || '').trim());
  if (m3) return `#${m3[1]}${m3[1]}${m3[2]}${m3[2]}${m3[3]}${m3[3]}`;
  return '#3e66c9';
}

function formatDateTime(iso) {
  if (!iso) return '-';
  try {
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return iso;
    return d.toLocaleString();
  } catch {
    return iso;
  }
}

function syncThemeColorMeta() {
  try {
    const accent = getComputedStyle(document.documentElement).getPropertyValue('--accent').trim();
    const meta = document.querySelector('meta[name="theme-color"]');
    if (meta && accent) {
      meta.setAttribute('content', accent);
    }
  } catch {  }
}

function reloadThemeCss() {
  const link = document.querySelector('link[href^="/css/theme.css"]');
  if (link) {
    link.onload = syncThemeColorMeta;
    link.href = `/css/theme.css?v=${Date.now()}`;
  }
}

function refreshFaviconLinks() {
  state.faviconVersion = Date.now();
  const nextHref = `/favicon.ico?v=${state.faviconVersion}`;
  document.querySelectorAll('link[rel="icon"], link[rel="shortcut icon"]').forEach((el) => el.remove());
  const link = document.createElement('link');
  link.rel = 'icon';
  link.href = nextHref;
  document.head.appendChild(link);
}

function formatGender(g) {
  switch ((g || '').toLowerCase()) {
    case 'male': return t('accGenderMale');
    case 'female': return t('accGenderFemale');
    case 'other': return t('accGenderOther');
    case 'prefer_not_to_say': return t('accGenderPreferNot');
    default: return t('accGenderUnset');
  }
}

function fullName(u) {
  const parts = [u.firstName, u.middleName, u.lastName].filter((s) => s && s.trim());
  return parts.length ? parts.join(' ') : '-';
}

function closeAllCustomSelects(exceptWrap = null) {
  document.querySelectorAll('.custom-select-wrap.active').forEach((wrap) => {
    if (wrap !== exceptWrap) wrap.classList.remove('active');
  });
}

function renderCustomSelect(id, options, selectedValue) {
  const active = options.find((o) => o.value === selectedValue) || options[0] || { value: '', label: '' };
  return `
    <div class="custom-select-wrap adm-select-wrap" id="${id}-wrap" data-value="${esc(active.value)}">
      <div class="select-trigger" id="${id}-trigger" tabindex="0" role="button">${esc(active.label)}</div>
      <div class="select-options">
        ${options.map((o) => `
          <div class="select-option ${o.value === active.value ? 'selected' : ''}" data-select-value="${esc(o.value)}">
            ${esc(o.label)}
          </div>
        `).join('')}
      </div>
    </div>
  `;
}

function getCustomSelectValue(id) {
  return document.getElementById(`${id}-wrap`)?.dataset.value ?? '';
}

function bindCustomSelect(id, onChange) {
  const wrap = document.getElementById(`${id}-wrap`);
  const trigger = document.getElementById(`${id}-trigger`);
  if (!wrap || !trigger) return;

  trigger.addEventListener('click', (e) => {
    e.stopPropagation();
    const willOpen = !wrap.classList.contains('active');
    closeAllCustomSelects(wrap);
    wrap.classList.toggle('active', willOpen);
  });

  wrap.querySelectorAll('.select-option').forEach((opt) => {
    opt.addEventListener('click', (e) => {
      e.stopPropagation();
      const val = opt.dataset.selectValue ?? '';
      wrap.dataset.value = val;
      trigger.textContent = opt.textContent.trim();
      wrap.querySelectorAll('.select-option').forEach((o) => o.classList.toggle('selected', o === opt));
      wrap.classList.remove('active');
      if (onChange) onChange(val);
    });
  });
}

async function navigateTo(tabId, { replace = false } = {}) {
  const target = NAV_ITEMS.find((x) => x.id === tabId) || NAV_ITEMS[0];
  state.activeTab = target.id;
  state.sidebarOpen = false;
  if (window.location.pathname !== target.path) {
    if (replace) {
      window.history.replaceState({ tab: target.id }, '', target.path);
    } else {
      window.history.pushState({ tab: target.id }, '', target.path);
    }
  }
  render();
  await loadTabData(target.id);
}

window.addEventListener('popstate', async () => {
  if (!state.user?.isAdmin) return;
  const nextTab = resolveRouteFromPath(window.location.pathname);
  if (nextTab !== state.activeTab) {
    state.activeTab = nextTab;
    state.sidebarOpen = false;
    render();
    await loadTabData(nextTab);
  }
});

const ICON_GLOBE = `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="10"/><line x1="2" y1="12" x2="22" y2="12"/><path d="M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z"/></svg>`;
const ICON_USER = `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/></svg>`;

function closeModal() {
  modalRoot.innerHTML = '';
}

function showConfirmModal(title, message, onConfirm, isDanger = false) {
  modalRoot.innerHTML = `
    <div class="adm-modal-overlay" id="adm-modal-overlay">
      <div class="adm-modal">
        <h3 class="adm-modal-title">${esc(title)}</h3>
        <div class="modal-body">${esc(message)}</div>
        <div class="adm-modal-footer">
          <button type="button" class="adm-btn" id="adm-modal-cancel">${esc(t('cancel'))}</button>
          <button type="button" class="adm-btn ${isDanger ? 'adm-btn-danger' : 'adm-btn-primary'}" id="adm-modal-ok">${esc(t('confirm'))}</button>
        </div>
      </div>
    </div>
  `;
  document.getElementById('adm-modal-cancel').onclick = closeModal;
  document.getElementById('adm-modal-overlay').onclick = (e) => {
    if (e.target.id === 'adm-modal-overlay') closeModal();
  };
  document.getElementById('adm-modal-ok').onclick = async () => {
    closeModal();
    await onConfirm();
  };
}

function renderHeader(showHamburger) {
  const userDisplay = state.user ? (state.user.username || state.user.email || state.user.id) : '';
  const userSub = state.user?.email || '';
  return `
    <header class="app-header">
      <div class="header-left">
        ${showHamburger ? `
          <button type="button" class="hamburger-btn" id="btn-toggle-sidebar" aria-label="Menu">
            <span class="hamburger-line"></span>
            <span class="hamburger-line"></span>
            <span class="hamburger-line"></span>
          </button>
        ` : ''}
        <span class="brand-link">${esc(state.brandName)} ${esc(t('adminSuffix'))}</span>
      </div>
      <div class="header-right">
        <div class="header-dropdown-wrap ${state.langMenuOpen ? 'active' : ''}" id="lang-menu-wrap">
          <button type="button" class="icon-square-btn" id="btn-lang-menu" title="Language">${ICON_GLOBE}</button>
          <div class="header-dropdown">
            ${SUPPORTED_LANGUAGES.map((l) => `
              <button type="button" class="dropdown-item-btn ${l.code === state.lang ? 'selected' : ''}" data-pick-lang="${l.code}">
                ${esc(l.nativeName)}
              </button>
            `).join('')}
          </div>
        </div>
        ${state.user ? `
          <div class="header-dropdown-wrap ${state.accountMenuOpen ? 'active' : ''}" id="account-menu-wrap">
            <button type="button" class="icon-square-btn" id="btn-account-menu" title="${esc(userDisplay)}">${ICON_USER}</button>
            <div class="header-dropdown account-dropdown">
              <div class="account-dropdown-header">
                <div class="account-dropdown-name">${esc(userDisplay)}</div>
                ${userSub ? `<div class="account-dropdown-sub">${esc(userSub)}</div>` : ''}
              </div>
              <button type="button" class="dropdown-item-btn danger" id="btn-signout">${esc(t('signOut'))}</button>
            </div>
          </div>
        ` : ''}
      </div>
    </header>
  `;
}

function renderSidebarDrawer() {
  return `
    <div class="sidebar-overlay ${state.sidebarOpen ? 'active' : ''}" id="sidebar-overlay"></div>
    <nav class="sidebar-menu ${state.sidebarOpen ? 'active' : ''} ${state.sidebarExpanded ? 'expanded' : ''}" id="sidebar-drawer">
      <ul class="menu-list">
        ${NAV_ITEMS.map((item) => `
          <li>
            <button type="button" class="menu-link-base ${state.activeTab === item.id ? 'menu-item-active' : ''}" title="${esc(t(item.key))}" data-nav="${item.id}">
              ${NAV_ICONS[item.id] || ''}
              <span>${esc(t(item.key))}</span>
            </button>
          </li>
        `).join('')}
      </ul>
    </nav>
  `;
}

function renderStatusSpan(tab) {
  const s = state.tabStatus[tab];
  return `<span data-tab-status="${tab}" class="adm-status-inline ${s ? (s.isError ? 'err' : 'ok') : ''}">${s ? esc(s.message) : ''}</span>`;
}

function renderHomeTab() {
  const st = state.status;
  if (!st) return `<div class="adm-empty">${esc(t('loading'))}</div>`;
  const currentServerLang = st.language || 'en-US';

  return `
    <h1 class="pi-page-title">${esc(t('navHome'))}</h1>

    <div class="pi-card">
      <div class="pi-card-padded">
        <div class="adm-hero" style="margin-bottom:20px;">
          <img class="adm-hero-logo" src="/favicon.ico?v=${state.faviconVersion}" alt="Logo">
          <div>
            <h2 class="adm-hero-title">${esc(st.productName)}</h2>
            <div class="adm-hero-sub">${esc(t('homeVersion'))}: v${esc(st.version)}</div>
          </div>
        </div>

        <div class="adm-field" style="max-width:340px; margin-bottom:20px;">
          <label class="adm-label">${esc(t('homeServerLang'))}</label>
          <div class="adm-input-row">
            <div style="flex:1;">
              ${renderCustomSelect(
                'home-server-lang',
                SUPPORTED_LANGUAGES.map((l) => ({ value: l.code, label: l.nativeName })),
                currentServerLang
              )}
            </div>
            ${renderStatusSpan('home')}
          </div>
        </div>

        ${st.startupWarning ? `<div class="ic-danger-note">${esc(st.startupWarning)}</div>` : ''}

        <div class="adm-stats-grid">
          <div class="adm-stat-box">
            <div class="adm-stat-label">${esc(t('homeUsersCount'))}</div>
            <div class="adm-stat-value">${st.usersCount}</div>
          </div>
          <div class="adm-stat-box">
            <div class="adm-stat-label">${esc(t('homeOAuthCount'))}</div>
            <div class="adm-stat-value">${st.oAuthAppsCount}</div>
          </div>
          <div class="adm-stat-box">
            <div class="adm-stat-label">${esc(t('homeVisitorUrl'))}</div>
            <div class="adm-stat-value mono">${esc(st.visitorListenUrl)}</div>
          </div>
          <div class="adm-stat-box">
            <div class="adm-stat-label">${esc(t('homeAdminUrl'))}</div>
            <div class="adm-stat-value mono">${esc(st.adminListenUrl)}</div>
          </div>
        </div>
      </div>
    </div>
  `;
}

function renderColorField(id, label, value) {
  return `
    <div class="adm-field">
      <label class="adm-label" for="${id}">${esc(label)}</label>
      <div class="adm-color-wrap">
        <input type="color" class="adm-color-swatch" data-swatch-for="${id}" value="${esc(toPickerHex(value))}">
        <input type="text" class="adm-input adm-mono" id="${id}" value="${esc(value)}">
      </div>
    </div>
  `;
}

function renderStyleTab() {
  const data = state.styleData;
  if (!data) return `<div class="adm-empty">${esc(t('loading'))}</div>`;
  const th = data.theme;

  return `
    <h1 class="pi-page-title">${esc(t('navStyle'))}</h1>
    <div class="adm-action-bar">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-save-style">${esc(t('save'))}</button>
      <button type="button" class="adm-btn" id="btn-reset-style">${esc(t('resetDefaults'))}</button>
      ${renderStatusSpan('style')}
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('styleBrandTitle'))}</div></div>
      <div class="pi-card-padded">
        <div class="adm-field" style="max-width:400px;">
          <input type="text" class="adm-input" id="style-brand-name" value="${esc(data.brandName)}">
        </div>
      </div>
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('styleFaviconTitle'))}</div></div>
      <div class="adm-item-row">
        <div style="display:flex; align-items:center; gap:14px; min-width:0; flex:1;">
          <img class="adm-favicon-preview" src="/favicon.ico?v=${state.faviconVersion}" alt="Favicon">
          <div class="pi-row-label">${esc(data.hasCustomFavicon ? t('styleFaviconCustom') : t('styleFaviconDefault'))}</div>
        </div>
        <div class="adm-row-actions">
          <input type="file" id="favicon-file-input" accept=".ico,.png,image/x-icon,image/png" style="display:none;">
          <button type="button" class="adm-btn adm-btn-sm" id="btn-upload-favicon">${esc(t('styleFaviconSelect'))}</button>
          <button type="button" class="adm-btn adm-btn-sm" id="btn-reset-favicon" ${data.hasCustomFavicon ? '' : 'disabled'}>${esc(t('styleFaviconReset'))}</button>
        </div>
      </div>
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('styleAppearanceTitle'))}</div></div>
      <div class="pi-card-padded">
        <p class="pi-lead pi-lead-tight">${esc(t('styleAppearanceSub'))}</p>

        <div class="adm-section-heading">${esc(t('styleGlobalTitle'))}</div>
        <div class="adm-color-grid">
          <div class="adm-field">
            <label class="adm-label" for="th-radius">${esc(t('styleRadius'))}</label>
            <input type="number" min="0" max="32" class="adm-input" id="th-radius" value="${th.radiusPx}">
          </div>
          ${renderColorField('th-accent', t('styleAccent'), th.accent)}
          ${renderColorField('th-accent-hover', t('styleAccentHover'), th.accentHover)}
          ${renderColorField('th-on-accent', t('styleOnAccent'), th.onAccent)}
        </div>

        <div class="adm-section-heading">${esc(t('styleLightTitle'))}</div>
        <div class="adm-color-grid">
          ${renderColorField('th-l-bg', t('styleBg'), th.lightBgColor)}
          ${renderColorField('th-l-text', t('styleText'), th.lightTextColor)}
          ${renderColorField('th-l-card', t('styleCard'), th.lightCardBg)}
          ${renderColorField('th-l-border', t('styleBorder'), th.lightBorderColor)}
          ${renderColorField('th-l-drop', t('styleDropdown'), th.lightDropdownBg)}
          ${renderColorField('th-l-input', t('styleInput'), th.lightInputBg)}
        </div>

        <div class="adm-section-heading">${esc(t('styleDarkTitle'))}</div>
        <div class="adm-color-grid">
          ${renderColorField('th-d-bg', t('styleBg'), th.darkBgColor)}
          ${renderColorField('th-d-text', t('styleText'), th.darkTextColor)}
          ${renderColorField('th-d-card', t('styleCard'), th.darkCardBg)}
          ${renderColorField('th-d-border', t('styleBorder'), th.darkBorderColor)}
          ${renderColorField('th-d-drop', t('styleDropdown'), th.darkDropdownBg)}
          ${renderColorField('th-d-input', t('styleInput'), th.darkInputBg)}
        </div>
      </div>
    </div>
  `;
}

function renderEmailTab() {
  const data = state.emailData;
  if (!data) return `<div class="adm-empty">${esc(t('loading'))}</div>`;
  const smtp = data.smtp;
  const n = data.notifications;
  const et = data.emailTheme;

  const notifyRows = [
    { key: 'register', prop: 'registerEnabled', label: t('emailNotifyRegister'), enabled: n.registerEnabled, path: n.registerPath },
    { key: 'login', prop: 'loginEnabled', label: t('emailNotifyLogin'), enabled: n.loginEnabled, path: n.loginPath },
    { key: 'logout', prop: 'logoutEnabled', label: t('emailNotifyLogout'), enabled: n.logoutEnabled, path: n.logoutPath },
    { key: 'oauth', prop: 'oAuthAuthorizeEnabled', label: t('emailNotifyOAuth'), enabled: n.oAuthAuthorizeEnabled, path: n.oAuthAuthorizePath },
    { key: 'security', prop: 'securityChangeEnabled', label: t('emailNotifySecurity'), enabled: n.securityChangeEnabled, path: n.securityChangePath }
  ];

  return `
    <h1 class="pi-page-title">${esc(t('navEmail'))}</h1>
    <div class="adm-action-bar">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-save-email-all">${esc(t('save'))}</button>
      <button type="button" class="adm-btn" id="btn-reset-email-theme">${esc(t('resetDefaults'))}</button>
      ${renderStatusSpan('email')}
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('emailSmtpTitle'))}</div></div>
      <div class="adm-item-row">
        <div class="adm-item-main">
          <div class="pi-row-value" style="margin-top:0; opacity:0.9;">${esc(smtp.summaryText)}</div>
        </div>
        <button type="button" class="adm-btn adm-btn-sm" id="btn-edit-smtp">${esc(t('edit'))}</button>
      </div>
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('emailNotifyTitle'))}</div></div>
      <div class="pi-card-padded" style="border-bottom:1px solid var(--input-border);">
        <div class="adm-field">
          <label class="adm-label" for="notify-global-base">${esc(t('emailGlobalBaseUrl'))}</label>
          <input type="text" class="adm-input" id="notify-global-base" value="${esc(n.globalBaseUrl || '')}" placeholder="https://account.example.com">
          <div class="adm-hint">${esc(t('emailGlobalBaseUrlHint'))}</div>
        </div>
      </div>
      ${notifyRows.map((r) => `
        <div class="adm-item-row">
          <div class="adm-item-main">
            <div class="pi-row-label">${esc(r.label)}</div>
            <div class="adm-item-meta adm-mono" id="notify-path-text-${r.key}">
              ${r.path ? esc(t('emailPathPrefix') + r.path) : esc(t('emailPathDisabled'))}
            </div>
          </div>
          <div class="adm-row-actions">
            <button type="button" class="adm-btn adm-btn-sm" data-edit-notify-path="${r.key}">${esc(t('edit'))}</button>
            <button type="button" class="notif-switch ${r.enabled ? 'active' : ''}" data-toggle-notify="${r.prop}" aria-pressed="${r.enabled}"></button>
          </div>
        </div>
      `).join('')}
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('emailThemeTitle'))}</div></div>
      <div class="pi-card-padded">
        <div class="adm-color-grid">
          ${renderColorField('et-outer', t('emailOuterBg'), et.outerBgColor)}
          ${renderColorField('et-card', t('emailCardBg'), et.cardBgColor)}
          ${renderColorField('et-border', t('emailBorder'), et.borderColor)}
          ${renderColorField('et-text', t('emailText'), et.textColor)}
          ${renderColorField('et-sec', t('emailSecText'), et.secondaryTextColor)}
          ${renderColorField('et-footer', t('emailFooterText'), et.footerTextColor)}
          ${renderColorField('et-accent', t('emailAccent'), et.accentColor)}
          ${renderColorField('et-on-accent', t('emailOnAccent'), et.onAccentColor)}
        </div>
      </div>
    </div>
  `;
}

function renderPolicyTab() {
  const docs = state.policyData;
  if (!docs) return `<div class="adm-empty">${esc(t('loading'))}</div>`;
  const currentMd = docs.languages?.[state.policyLang] ?? '';

  return `
    <h1 class="pi-page-title">${esc(t('navPolicy'))}</h1>
    <div class="adm-action-bar">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-save-policy">${esc(t('save'))}</button>
      <button type="button" class="adm-btn" id="btn-reset-policy">${esc(t('resetDefaults'))}</button>
      ${renderStatusSpan('policy')}
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('policyTitle'))}</div></div>
      <div class="pi-card-padded">
        <p class="pi-lead pi-lead-tight">${esc(t('policySub'))}</p>
        <div class="adm-field" style="max-width:280px;">
          <label class="adm-label">${esc(t('policyLangLabel'))}</label>
          ${renderCustomSelect(
            'policy-lang-select',
            SUPPORTED_LANGUAGES.map((l) => ({ value: l.code, label: `${l.nativeName} (${l.code})` })),
            state.policyLang
          )}
        </div>
        <div class="adm-field">
          <textarea id="policy-md-textarea" class="adm-textarea policy-editor">${esc(currentMd)}</textarea>
        </div>
      </div>
    </div>
  `;
}

function renderOAuthTab() {
  const ep = state.oauthEndpoints;
  const apps = state.oauthApps || [];
  const isSearching = Boolean(state.oauthSearch.trim());
  const regularApps = apps.filter((a) => !a.isSystem);

  return `
    <h1 class="pi-page-title">${esc(t('navOAuth'))}</h1>

    ${ep ? `
      <div class="pi-card">
        <div class="adm-item-row">
          <div class="adm-item-main">
            <div class="pi-row-label">${esc(t('oauthEndpointsTitle'))}</div>
            <div class="adm-item-meta adm-mono">
              Discovery: ${esc(ep.discovery)}<br>
              JWKS: ${esc(ep.jwks)}<br>
              Authorize: ${esc(ep.authorize)} | Token: ${esc(ep.token)} | UserInfo: ${esc(ep.userInfo)}
            </div>
          </div>
          <button type="button" class="adm-btn adm-btn-sm" id="btn-copy-endpoints">${esc(t('oauthCopyEndpoints'))}</button>
        </div>
      </div>
    ` : ''}

    <div class="adm-toolbar">
      <input type="text" class="adm-input" id="oauth-search-input" value="${esc(state.oauthSearch)}" placeholder="${esc(t('oauthSearchPlaceholder'))}">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-add-oauth">${esc(t('oauthAddBtn'))}</button>
      ${renderStatusSpan('oauth')}
    </div>

    <div class="pi-card">
      ${apps.length === 0 ? `<div class="adm-empty">-</div>` : apps.map((a) => {
        const regIdx = a.isSystem ? -1 : regularApps.findIndex((x) => x.id === a.id);
        const canUp = !a.isSystem && !isSearching && regIdx > 0;
        const canDown = !a.isSystem && !isSearching && regIdx >= 0 && regIdx < regularApps.length - 1;
        const uris = (a.redirectUris || '').split(/\r?\n/).filter(Boolean).join(', ');
        return `
          <div class="adm-item-row">
            <div class="adm-item-main">
              <div class="adm-item-title">
                <span>${esc(a.displayName)}</span>
                ${a.isSystem ? `<span class="adm-badge">${esc(t('oauthBuiltInBadge'))}</span>` : ''}
              </div>
              <div class="adm-item-meta adm-mono">
                Client ID: ${esc(a.clientId)} &nbsp;·&nbsp; Secret: ${a.clientSecret ? '••••••••' : esc(t('oauthNoSecret'))}
              </div>
              <div class="adm-item-meta adm-mono">
                Redirect: ${esc(uris || '-')}
              </div>
              <div class="adm-item-meta">
                ${esc(t('oauthCreatedAt'))}: ${esc(formatDateTime(a.createdAt))}
              </div>
            </div>
            <div class="adm-row-actions">
              <button type="button" class="adm-btn adm-btn-sm" data-oauth-edit="${esc(a.id)}">${esc(t('edit'))}</button>
              <button type="button" class="adm-btn adm-btn-sm" data-oauth-up="${esc(a.id)}" ${canUp ? '' : 'disabled'}>${esc(t('oauthMoveUp'))}</button>
              <button type="button" class="adm-btn adm-btn-sm" data-oauth-down="${esc(a.id)}" ${canDown ? '' : 'disabled'}>${esc(t('oauthMoveDown'))}</button>
              <button type="button" class="adm-btn adm-btn-sm" data-oauth-copy-id="${esc(a.id)}">${esc(t('oauthCopyId'))}</button>
              <button type="button" class="adm-btn adm-btn-sm" data-oauth-copy-secret="${esc(a.id)}" ${a.clientSecret ? '' : 'disabled'}>${esc(t('oauthCopySecret'))}</button>
              <button type="button" class="adm-btn adm-btn-sm adm-btn-danger" data-oauth-del="${esc(a.id)}" ${a.isSystem ? 'disabled' : ''}>${esc(t('delete'))}</button>
            </div>
          </div>
        `;
      }).join('')}
    </div>
  `;
}

function renderAccountsTab() {
  const users = state.users || [];
  return `
    <h1 class="pi-page-title">${esc(t('navAccounts'))}</h1>
    <div class="adm-toolbar">
      <input type="text" class="adm-input" id="user-search-input" value="${esc(state.userSearch)}" placeholder="${esc(t('accSearchPlaceholder'))}">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-create-user">${esc(t('accCreateBtn'))}</button>
      ${renderStatusSpan('accounts')}
    </div>

    <div class="pi-card">
      ${users.length === 0 ? `<div class="adm-empty">-</div>` : users.map((u) => `
        <div class="adm-item-row">
          <div class="adm-item-main">
            <div class="adm-item-title">
              <span>${esc(fullName(u) !== '-' ? fullName(u) : (u.username || u.email || u.id))}</span>
              ${u.isAdmin ? `<span class="adm-badge">${esc(t('accAdminBadge'))}</span>` : ''}
            </div>
            <div class="adm-item-meta adm-mono">
              ${esc(u.username || '-')} &nbsp;·&nbsp; ${esc(u.email || '-')}
            </div>
            <div class="adm-item-meta">
              ${esc(t('accBirthDate'))}: ${esc(u.birthDate || '-')} &nbsp;·&nbsp; ${esc(t('accGender'))}: ${esc(formatGender(u.gender))} &nbsp;·&nbsp; ${esc(formatDateTime(u.createdAt))}
            </div>
          </div>
          <div class="adm-row-actions">
            <button type="button" class="adm-btn adm-btn-sm" data-user-edit="${esc(u.id)}">${esc(t('edit'))}</button>
            <button type="button" class="adm-btn adm-btn-sm adm-btn-danger" data-user-del="${esc(u.id)}" ${u.isAdmin ? 'disabled' : ''}>${esc(t('delete'))}</button>
          </div>
        </div>
      `).join('')}
    </div>
  `;
}

function renderConfigTab() {
  const cfg = state.networkConfig;
  if (!cfg) return `<div class="adm-empty">${esc(t('loading'))}</div>`;

  return `
    <h1 class="pi-page-title">${esc(t('navConfig'))}</h1>
    <div class="adm-action-bar">
      <button type="button" class="adm-btn adm-btn-primary" id="btn-save-network">${esc(t('save'))}</button>
      ${renderStatusSpan('config')}
    </div>

    <div class="pi-card">
      <div class="pi-card-header"><div class="pi-note-title">${esc(t('cfgNetworkTitle'))}</div></div>
      <div class="pi-card-padded">
        <div class="adm-field">
          <label class="adm-label" for="cfg-listen-ip">${esc(t('cfgListenIp'))}</label>
          <input type="text" class="adm-input" id="cfg-listen-ip" value="${esc(cfg.listenIp)}">
        </div>

        <div class="adm-field">
          <label class="adm-label" for="cfg-visitor-port">${esc(t('cfgVisitorPort'))}</label>
          <input type="number" min="1" max="65535" class="adm-input" id="cfg-visitor-port" value="${cfg.listenPort}">
        </div>

        <div class="adm-field">
          <label class="adm-label" for="cfg-admin-port">${esc(t('cfgAdminPort'))}</label>
          <input type="number" min="1" max="65535" class="adm-input" id="cfg-admin-port" value="${cfg.adminPanelPort}">
        </div>

        <div class="adm-field">
          <label class="adm-label" for="cfg-public-url">${esc(t('cfgPublicUrl'))}</label>
          <input type="text" class="adm-input" id="cfg-public-url" value="${esc(cfg.publicBaseUrl || '')}" placeholder="https://account.example.com">
          <div class="adm-hint">${esc(t('cfgPublicUrlHint'))}</div>
        </div>
      </div>
    </div>
  `;
}

function renderSetupView(animate) {
  return `
    ${renderHeader(false)}
    <main class="page-main">
      <div class="login-container ${animate ? 'page-enter' : ''}" style="text-align:left;">
        <h1 style="text-align:center;">${esc(t('setupTitle'))}</h1>
        <p style="text-align:center; margin-bottom:24px;">${esc(t('setupDesc'))}</p>
        <div class="pi-card">
          <div class="pi-card-padded">
            <div class="adm-field">
              <label class="adm-label">${esc(t('accUsername'))}</label>
              <input type="text" class="adm-input" id="setup-username">
            </div>
            <div class="adm-field">
              <label class="adm-label">${esc(t('accEmail'))}</label>
              <input type="email" class="adm-input" id="setup-email">
            </div>
            <div class="adm-field">
              <label class="adm-label">${esc(t('accPasswordCreate'))}</label>
              <input type="password" class="adm-input" id="setup-password">
            </div>
            <div class="adm-modal-error" id="setup-error"></div>
            <div style="margin-top:18px;">
              <button type="button" class="adm-btn adm-btn-primary" style="width:100%;" id="btn-setup-submit">${esc(t('setupBtn'))}</button>
            </div>
          </div>
        </div>
      </div>
    </main>
  `;
}

function renderOAuthErrorView(animate) {
  return `
    ${renderHeader(false)}
    <main class="page-main">
      <div class="login-container ${animate ? 'page-enter' : ''}">
        <h1>${esc(t('oauthErrorTitle'))}</h1>
        <p>${esc(t('oauthErrorHint'))}</p>
        <p class="adm-mono" style="margin-bottom:24px; color:var(--danger);">${esc(state.oauthError)}</p>
        <button type="button" class="adm-btn adm-btn-primary" id="btn-retry-oauth">${esc(t('signInOAuth'))}</button>
      </div>
    </main>
  `;
}

function renderForbiddenView(animate) {
  return `
    ${renderHeader(false)}
    <main class="page-main">
      <div class="admin-forbidden-wrap ${animate ? 'page-enter' : ''}">
        <p class="admin-forbidden-text">${esc(t('cannotView'))}</p>
      </div>
    </main>
  `;
}

function consumePageEnter(viewKey) {
  if (state.lastAnimatedViewKey === viewKey) {
    return false;
  }
  state.lastAnimatedViewKey = viewKey;
  return true;
}

function syncOverlayStates() {
  document.getElementById('sidebar-overlay')?.classList.toggle('active', state.sidebarOpen);
  const drawer = document.getElementById('sidebar-drawer');
  if (drawer) {
    drawer.classList.toggle('active', state.sidebarOpen);
    drawer.classList.toggle('expanded', state.sidebarExpanded);
  }
  document.getElementById('lang-menu-wrap')?.classList.toggle('active', state.langMenuOpen);
  document.getElementById('account-menu-wrap')?.classList.toggle('active', state.accountMenuOpen);
}

window.addEventListener('resize', () => {
  const mode = getSidebarMode();
  if (mode === state.lastSidebarMode) return;
  state.lastSidebarMode = mode;
  state.sidebarOpen = false;
  if (mode === 'rail') {
    state.sidebarExpanded = false;
  } else if (mode === 'wide') {
    state.sidebarExpanded = true;
  }
  syncOverlayStates();
});

function render() {
  document.title = `SSO Dashboard`;

  if (!state.authChecked) {
    appRoot.innerHTML = `${renderHeader(false)}<main class="page-main"><div class="admin-forbidden-wrap"><p>${esc(t('loading'))}</p></div></main>`;
    bindHeaderEvents();
    return;
  }

  if (!state.user) {
    if (!state.hasUsers) {
      appRoot.innerHTML = renderSetupView(consumePageEnter('setup'));
      bindHeaderEvents();
      bindSetupEvents();
      return;
    }
    if (state.oauthError) {
      appRoot.innerHTML = renderOAuthErrorView(consumePageEnter('oauth-error'));
      bindHeaderEvents();
      document.getElementById('btn-retry-oauth')?.addEventListener('click', () => {
        window.location.href = '/api/admin/v1/auth/oauth/login';
      });
      return;
    }
    appRoot.innerHTML = `${renderHeader(false)}<main class="page-main"><div class="admin-forbidden-wrap"><p>${esc(t('loading'))}</p></div></main>`;
    bindHeaderEvents();
    return;
  }

  if (!state.user.isAdmin) {
    appRoot.innerHTML = renderForbiddenView(consumePageEnter('forbidden'));
    bindHeaderEvents();
    return;
  }

  let tabHtml = '';
  switch (state.activeTab) {
    case 'home': tabHtml = renderHomeTab(); break;
    case 'style': tabHtml = renderStyleTab(); break;
    case 'email': tabHtml = renderEmailTab(); break;
    case 'policy': tabHtml = renderPolicyTab(); break;
    case 'oauth': tabHtml = renderOAuthTab(); break;
    case 'accounts': tabHtml = renderAccountsTab(); break;
    case 'config': tabHtml = renderConfigTab(); break;
  }

  const animate = consumePageEnter(`tab:${state.activeTab}`);
  appRoot.innerHTML = `
    ${renderHeader(true)}
    ${renderSidebarDrawer()}
    <main class="page-main">
      <div class="pi-container admin-container ${animate ? 'page-enter' : ''}">
        ${tabHtml}
      </div>
    </main>
  `;

  bindHeaderEvents();
  bindNavEvents();
  bindTabEvents();
}

function bindHeaderEvents() {
  document.getElementById('btn-toggle-sidebar')?.addEventListener('click', () => {
    if (window.innerWidth < 560) {
      state.sidebarOpen = !state.sidebarOpen;
    } else {
      state.sidebarExpanded = !state.sidebarExpanded;
    }
    syncOverlayStates();
  });

  document.getElementById('sidebar-overlay')?.addEventListener('click', () => {
    state.sidebarOpen = false;
    syncOverlayStates();
  });

  document.getElementById('btn-lang-menu')?.addEventListener('click', (e) => {
    e.stopPropagation();
    state.langMenuOpen = !state.langMenuOpen;
    state.accountMenuOpen = false;
    syncOverlayStates();
  });

  document.getElementById('btn-account-menu')?.addEventListener('click', (e) => {
    e.stopPropagation();
    state.accountMenuOpen = !state.accountMenuOpen;
    state.langMenuOpen = false;
    syncOverlayStates();
  });

  document.querySelectorAll('[data-pick-lang]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.lang = btn.dataset.pickLang;
      state.langMenuOpen = false;
      try { localStorage.setItem(LANG_STORAGE_KEY, state.lang); } catch {  }
      render();
    });
  });

  document.getElementById('btn-signout')?.addEventListener('click', async () => {
    await api.logout();
    state.user = null;
    state.accountMenuOpen = false;
    window.location.href = '/api/admin/v1/auth/oauth/login';
  });
}

function bindNavEvents() {
  document.querySelectorAll('[data-nav]').forEach((btn) => {
    btn.addEventListener('click', () => {
      navigateTo(btn.dataset.nav);
    });
  });
}

function bindSetupEvents() {
  document.getElementById('btn-setup-submit')?.addEventListener('click', async () => {
    const errEl = document.getElementById('setup-error');
    errEl.textContent = '';
    const res = await api.initAdmin({
      username: document.getElementById('setup-username').value.trim(),
      email: document.getElementById('setup-email').value.trim(),
      password: document.getElementById('setup-password').value
    });
    if (!res.ok) {
      errEl.textContent = res.message;
      return;
    }
    state.hasUsers = true;
    state.user = res.data?.user || null;
    await navigateTo('home', { replace: true });
  });
}

function bindColorSwatches() {
  document.querySelectorAll('[data-swatch-for]').forEach((swatch) => {
    const input = document.getElementById(swatch.dataset.swatchFor);
    if (!input) return;
    swatch.addEventListener('input', () => {
      input.value = swatch.value;
    });
    input.addEventListener('input', () => {
      swatch.value = toPickerHex(input.value);
    });
  });
}

function bindTabEvents() {
  bindColorSwatches();

  bindCustomSelect('home-server-lang', async (val) => {
    const res = await api.setServerLanguage(val);
    if (!res.ok) {
      setTabStatus('home', res.message, true);
      return;
    }
    if (state.status) state.status.language = val;
    setTabStatus('home', t('saved'), false);
  });

  document.getElementById('btn-save-style')?.addEventListener('click', async () => {
    const payload = {
      brandName: document.getElementById('style-brand-name').value.trim(),
      theme: {
        radiusPx: parseInt(document.getElementById('th-radius').value, 10) || 0,
        accent: document.getElementById('th-accent').value.trim(),
        accentHover: document.getElementById('th-accent-hover').value.trim(),
        onAccent: document.getElementById('th-on-accent').value.trim(),
        lightBgColor: document.getElementById('th-l-bg').value.trim(),
        lightTextColor: document.getElementById('th-l-text').value.trim(),
        lightCardBg: document.getElementById('th-l-card').value.trim(),
        lightBorderColor: document.getElementById('th-l-border').value.trim(),
        lightDropdownBg: document.getElementById('th-l-drop').value.trim(),
        lightInputBg: document.getElementById('th-l-input').value.trim(),
        darkBgColor: document.getElementById('th-d-bg').value.trim(),
        darkTextColor: document.getElementById('th-d-text').value.trim(),
        darkCardBg: document.getElementById('th-d-card').value.trim(),
        darkBorderColor: document.getElementById('th-d-border').value.trim(),
        darkDropdownBg: document.getElementById('th-d-drop').value.trim(),
        darkInputBg: document.getElementById('th-d-input').value.trim()
      }
    };
    const res = await api.saveStyle(payload);
    if (!res.ok) {
      setTabStatus('style', res.message, true);
      return;
    }
    state.styleData = res.data;
    state.brandName = res.data.brandName;
    reloadThemeCss();
    setTabStatus('style', t('saved'), false);
    render();
  });

  document.getElementById('btn-reset-style')?.addEventListener('click', () => {
    showConfirmModal(t('confirmResetTitle'), t('confirmResetMsg'), async () => {
      const res = await api.resetStyle();
      if (!res.ok) {
        setTabStatus('style', res.message, true);
        return;
      }
      state.styleData = res.data;
      reloadThemeCss();
      setTabStatus('style', t('saved'), false);
      render();
    });
  });

  document.getElementById('btn-upload-favicon')?.addEventListener('click', () => {
    document.getElementById('favicon-file-input')?.click();
  });

  document.getElementById('favicon-file-input')?.addEventListener('change', async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const res = await api.uploadFavicon(file);
    if (!res.ok) {
      setTabStatus('style', res.message, true);
      return;
    }
    state.styleData.hasCustomFavicon = true;
    refreshFaviconLinks();
    setTabStatus('style', t('saved'), false);
    render();
  });

  document.getElementById('btn-reset-favicon')?.addEventListener('click', () => {
    showConfirmModal(t('confirmResetTitle'), t('confirmResetMsg'), async () => {
      const res = await api.resetFavicon();
      if (!res.ok) {
        setTabStatus('style', res.message, true);
        return;
      }
      state.styleData.hasCustomFavicon = false;
      refreshFaviconLinks();
      setTabStatus('style', t('saved'), false);
      render();
    });
  });

  document.getElementById('btn-edit-smtp')?.addEventListener('click', openSmtpModal);

  document.querySelectorAll('[data-edit-notify-path]').forEach((btn) => {
    btn.addEventListener('click', () => openNotifyPathModal(btn.dataset.editNotifyPath));
  });

  document.querySelectorAll('[data-toggle-notify]').forEach((sw) => {
    sw.addEventListener('click', () => {
      const prop = sw.dataset.toggleNotify;
      const next = !state.emailData.notifications[prop];
      state.emailData.notifications[prop] = next;
      sw.classList.toggle('active', next);
      sw.setAttribute('aria-pressed', String(next));
    });
  });

  document.getElementById('btn-save-email-all')?.addEventListener('click', async () => {
    const n = state.emailData.notifications;
    const notifyPayload = {
      globalBaseUrl: document.getElementById('notify-global-base').value.trim(),
      registerEnabled: Boolean(n.registerEnabled),
      registerPath: n.registerPath,
      loginEnabled: Boolean(n.loginEnabled),
      loginPath: n.loginPath,
      logoutEnabled: Boolean(n.logoutEnabled),
      logoutPath: n.logoutPath,
      oAuthAuthorizeEnabled: Boolean(n.oAuthAuthorizeEnabled),
      oAuthAuthorizePath: n.oAuthAuthorizePath,
      securityChangeEnabled: Boolean(n.securityChangeEnabled),
      securityChangePath: n.securityChangePath
    };
    const r1 = await api.saveNotifications(notifyPayload);
    if (!r1.ok) {
      setTabStatus('email', r1.message, true);
      return;
    }

    const themePayload = {
      outerBgColor: document.getElementById('et-outer').value.trim(),
      cardBgColor: document.getElementById('et-card').value.trim(),
      borderColor: document.getElementById('et-border').value.trim(),
      textColor: document.getElementById('et-text').value.trim(),
      secondaryTextColor: document.getElementById('et-sec').value.trim(),
      footerTextColor: document.getElementById('et-footer').value.trim(),
      accentColor: document.getElementById('et-accent').value.trim(),
      onAccentColor: document.getElementById('et-on-accent').value.trim()
    };
    const r2 = await api.saveEmailTheme(themePayload);
    if (!r2.ok) {
      setTabStatus('email', r2.message, true);
      return;
    }

    state.emailData = r2.data;
    setTabStatus('email', t('saved'), false);
    render();
  });

  document.getElementById('btn-reset-email-theme')?.addEventListener('click', () => {
    showConfirmModal(t('confirmResetTitle'), t('confirmResetMsg'), async () => {
      const res = await api.resetEmailTheme();
      if (!res.ok) {
        setTabStatus('email', res.message, true);
        return;
      }
      state.emailData = res.data;
      setTabStatus('email', t('saved'), false);
      render();
    });
  });

  bindCustomSelect('policy-lang-select', (val) => {
    const editor = document.getElementById('policy-md-textarea');
    if (editor && state.policyData?.languages) {
      state.policyData.languages[state.policyLang] = editor.value;
    }
    state.policyLang = val;
    render();
  });

  document.getElementById('btn-save-policy')?.addEventListener('click', async () => {
    const editor = document.getElementById('policy-md-textarea');
    if (editor && state.policyData?.languages) {
      state.policyData.languages[state.policyLang] = editor.value;
    }
    const res = await api.savePolicy(state.policyData);
    if (!res.ok) {
      setTabStatus('policy', res.message, true);
      return;
    }
    state.policyData = res.data;
    setTabStatus('policy', t('saved'), false);
  });

  document.getElementById('btn-reset-policy')?.addEventListener('click', () => {
    showConfirmModal(t('confirmResetTitle'), t('confirmResetMsg'), async () => {
      const res = await api.resetPolicy();
      if (!res.ok) {
        setTabStatus('policy', res.message, true);
        return;
      }
      state.policyData = res.data;
      setTabStatus('policy', t('saved'), false);
      render();
    });
  });

  document.getElementById('btn-copy-endpoints')?.addEventListener('click', async () => {
    const ep = state.oauthEndpoints;
    if (!ep) return;
    const text = `Discovery: ${ep.discovery}\nJWKS: ${ep.jwks}\nAuthorize: ${ep.authorize}\nToken: ${ep.token}\nUserInfo: ${ep.userInfo}\nRevoke: ${ep.revocation}`;
    try { await navigator.clipboard.writeText(text); } catch {  }
    setTabStatus('oauth', t('copied'), false);
  });

  document.getElementById('oauth-search-input')?.addEventListener('input', async (e) => {
    state.oauthSearch = e.target.value;
    const res = await api.listOAuthApps(state.oauthSearch);
    if (res.ok) {
      state.oauthApps = res.data?.apps || [];
      render();
      const inp = document.getElementById('oauth-search-input');
      if (inp) { inp.focus(); inp.setSelectionRange(inp.value.length, inp.value.length); }
    }
  });

  document.getElementById('btn-add-oauth')?.addEventListener('click', () => openOAuthModal(null));

  document.querySelectorAll('[data-oauth-edit]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const app = state.oauthApps.find((x) => x.id === btn.dataset.oauthEdit);
      if (app) openOAuthModal(app);
    });
  });

  document.querySelectorAll('[data-oauth-up]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const res = await api.moveOAuthApp(btn.dataset.oauthUp, 'up');
      if (res.ok) await loadTabData('oauth');
    });
  });

  document.querySelectorAll('[data-oauth-down]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const res = await api.moveOAuthApp(btn.dataset.oauthDown, 'down');
      if (res.ok) await loadTabData('oauth');
    });
  });

  document.querySelectorAll('[data-oauth-copy-id]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const app = state.oauthApps.find((x) => x.id === btn.dataset.oauthCopyId);
      if (!app) return;
      try { await navigator.clipboard.writeText(app.clientId); } catch {  }
      setTabStatus('oauth', t('copied'), false);
    });
  });

  document.querySelectorAll('[data-oauth-copy-secret]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const app = state.oauthApps.find((x) => x.id === btn.dataset.oauthCopySecret);
      if (!app?.clientSecret) return;
      try { await navigator.clipboard.writeText(app.clientSecret); } catch {  }
      setTabStatus('oauth', t('copied'), false);
    });
  });

  document.querySelectorAll('[data-oauth-del]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const app = state.oauthApps.find((x) => x.id === btn.dataset.oauthDel);
      if (!app || app.isSystem) return;
      showConfirmModal(t('delete'), t('oauthDeleteConfirm', app.displayName), async () => {
        const res = await api.deleteOAuthApp(app.id);
        if (!res.ok) {
          setTabStatus('oauth', res.message, true);
          return;
        }
        await loadTabData('oauth');
      }, true);
    });
  });

  document.getElementById('user-search-input')?.addEventListener('input', async (e) => {
    state.userSearch = e.target.value;
    const res = await api.listUsers(state.userSearch);
    if (res.ok) {
      state.users = res.data?.users || [];
      render();
      const inp = document.getElementById('user-search-input');
      if (inp) { inp.focus(); inp.setSelectionRange(inp.value.length, inp.value.length); }
    }
  });

  document.getElementById('btn-create-user')?.addEventListener('click', () => openUserModal(null));

  document.querySelectorAll('[data-user-edit]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const u = state.users.find((x) => x.id === btn.dataset.userEdit);
      if (u) openUserModal(u);
    });
  });

  document.querySelectorAll('[data-user-del]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const u = state.users.find((x) => x.id === btn.dataset.userDel);
      if (!u || u.isAdmin) return;
      const label = u.username || u.email || u.id;
      showConfirmModal(t('delete'), t('accDeleteConfirm', label), async () => {
        const res = await api.deleteUser(u.id);
        if (!res.ok) {
          setTabStatus('accounts', res.message, true);
          return;
        }
        await loadTabData('accounts');
      }, true);
    });
  });

  document.getElementById('btn-save-network')?.addEventListener('click', async () => {
    const payload = {
      listenIp: document.getElementById('cfg-listen-ip').value.trim(),
      listenPort: parseInt(document.getElementById('cfg-visitor-port').value, 10) || 0,
      adminPanelPort: parseInt(document.getElementById('cfg-admin-port').value, 10) || 0,
      publicBaseUrl: document.getElementById('cfg-public-url').value.trim()
    };
    const res = await api.saveNetworkConfig(payload);
    if (!res.ok) {
      setTabStatus('config', res.message, true);
      return;
    }
    state.networkConfig = res.data.config;
    setTabStatus('config', res.data.adminListenerRestarting ? t('cfgRestartingHint') : t('saved'), false);
  });
}

function openSmtpModal() {
  const s = state.emailData.smtp;
  modalRoot.innerHTML = `
    <div class="adm-modal-overlay" id="adm-modal-overlay">
      <div class="adm-modal">
        <h3 class="adm-modal-title">${esc(t('emailSmtpTitle'))}</h3>
        <div class="adm-form-grid-2">
          <div class="adm-field">
            <label class="adm-label">${esc(t('emailSmtpHost'))}</label>
            <input type="text" class="adm-input" id="m-smtp-host" value="${esc(s.host || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('emailSmtpPort'))}</label>
            <input type="number" class="adm-input" id="m-smtp-port" value="${s.port || 587}">
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('emailSmtpSecurity'))}</label>
          ${renderCustomSelect(
            'm-smtp-sec',
            [
              { value: 'auto', label: 'Auto (465 SSL / 587 STARTTLS)' },
              { value: 'ssl', label: 'SSL / TLS (465)' },
              { value: 'starttls', label: 'STARTTLS (587)' },
              { value: 'none', label: 'None' }
            ],
            s.securityMode || 'auto'
          )}
        </div>
        <div class="adm-form-grid-2">
          <div class="adm-field">
            <label class="adm-label">${esc(t('emailSmtpFromEmail'))}</label>
            <input type="email" class="adm-input" id="m-smtp-from-email" value="${esc(s.fromEmail || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('emailSmtpFromName'))}</label>
            <input type="text" class="adm-input" id="m-smtp-from-name" value="${esc(s.fromName || '')}">
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('emailSmtpUsername'))}</label>
          <input type="text" class="adm-input" id="m-smtp-user" value="${esc(s.username || '')}">
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('emailSmtpPassword'))}</label>
          <input type="password" class="adm-input" id="m-smtp-pass" placeholder="${s.hasPassword ? '••••••••' : ''}">
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('emailSmtpTestRecipient'))}</label>
          <div class="adm-input-row">
            <input type="email" class="adm-input" id="m-smtp-test-to" placeholder="test@example.com">
            <button type="button" class="adm-btn" id="m-smtp-test-btn">${esc(t('emailSmtpSendTest'))}</button>
          </div>
        </div>
        <div class="adm-modal-error" id="m-smtp-err"></div>
        <div class="adm-modal-footer">
          <button type="button" class="adm-btn" id="m-smtp-cancel">${esc(t('cancel'))}</button>
          <button type="button" class="adm-btn adm-btn-primary" id="m-smtp-save">${esc(t('save'))}</button>
        </div>
      </div>
    </div>
  `;

  bindCustomSelect('m-smtp-sec');

  const readSmtp = () => ({
    host: document.getElementById('m-smtp-host').value.trim(),
    port: parseInt(document.getElementById('m-smtp-port').value, 10) || 587,
    securityMode: getCustomSelectValue('m-smtp-sec') || 'auto',
    fromEmail: document.getElementById('m-smtp-from-email').value.trim(),
    fromName: document.getElementById('m-smtp-from-name').value.trim(),
    username: document.getElementById('m-smtp-user').value.trim(),
    password: document.getElementById('m-smtp-pass').value
  });

  document.getElementById('m-smtp-cancel').onclick = closeModal;
  document.getElementById('adm-modal-overlay').onclick = (e) => {
    if (e.target.id === 'adm-modal-overlay') closeModal();
  };

  document.getElementById('m-smtp-test-btn').onclick = async () => {
    const errEl = document.getElementById('m-smtp-err');
    errEl.style.color = 'var(--danger)';
    errEl.textContent = '';
    const res = await api.sendTestEmail({
      recipient: document.getElementById('m-smtp-test-to').value.trim(),
      smtp: readSmtp()
    });
    if (!res.ok) {
      errEl.textContent = res.message;
      return;
    }
    errEl.style.color = 'var(--success)';
    errEl.textContent = t('emailSmtpTestSent');
  };

  document.getElementById('m-smtp-save').onclick = async () => {
    const errEl = document.getElementById('m-smtp-err');
    errEl.style.color = 'var(--danger)';
    errEl.textContent = '';
    const res = await api.saveSmtp(readSmtp());
    if (!res.ok) {
      errEl.textContent = res.message;
      return;
    }
    state.emailData = res.data;
    closeModal();
    setTabStatus('email', t('saved'), false);
    render();
  };
}

function openNotifyPathModal(key) {
  const n = state.emailData.notifications;
  const fieldMap = {
    register: 'registerPath',
    login: 'loginPath',
    logout: 'logoutPath',
    oauth: 'oAuthAuthorizePath',
    security: 'securityChangePath'
  };
  const prop = fieldMap[key];
  const current = n[prop] || '';

  modalRoot.innerHTML = `
    <div class="adm-modal-overlay" id="adm-modal-overlay">
      <div class="adm-modal">
        <h3 class="adm-modal-title">${esc(t('emailEditPathTitle'))}</h3>
        <div class="adm-field">
          <input type="text" class="adm-input adm-mono" id="m-notify-path-input" value="${esc(current)}" placeholder="/security/activity">
        </div>
        <div class="adm-modal-footer">
          <button type="button" class="adm-btn" id="m-np-cancel">${esc(t('cancel'))}</button>
          <button type="button" class="adm-btn adm-btn-primary" id="m-np-ok">${esc(t('confirm'))}</button>
        </div>
      </div>
    </div>
  `;
  document.getElementById('m-np-cancel').onclick = closeModal;
  document.getElementById('adm-modal-overlay').onclick = (e) => {
    if (e.target.id === 'adm-modal-overlay') closeModal();
  };
  document.getElementById('m-np-ok').onclick = () => {
    const val = document.getElementById('m-notify-path-input').value.trim();
    state.emailData.notifications[prop] = val;
    const textEl = document.getElementById(`notify-path-text-${key}`);
    if (textEl) {
      textEl.textContent = val ? (t('emailPathPrefix') + val) : t('emailPathDisabled');
    }
    closeModal();
  };
}

async function openOAuthModal(existing) {
  let defaultId = existing?.clientId || '';
  let defaultSecret = existing?.clientSecret || '';
  if (!existing) {
    const gen = await api.generateOAuthCredentials();
    if (gen.ok && gen.data) {
      defaultId = gen.data.clientId;
      defaultSecret = gen.data.clientSecret;
    }
  }

  modalRoot.innerHTML = `
    <div class="adm-modal-overlay" id="adm-modal-overlay">
      <div class="adm-modal">
        <h3 class="adm-modal-title">${esc(existing ? t('oauthEditTitle') : t('oauthAddTitle'))}</h3>
        <div class="adm-field">
          <label class="adm-label">${esc(t('oauthName'))}</label>
          <input type="text" class="adm-input" id="m-oa-name" value="${esc(existing?.displayName || '')}">
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('oauthIconUrl'))}</label>
          <input type="text" class="adm-input" id="m-oa-icon" value="${esc(existing?.iconUrl || '')}">
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('oauthClientId'))}</label>
          <div class="adm-input-row">
            <input type="text" class="adm-input adm-mono" id="m-oa-id" value="${esc(defaultId)}" ${existing?.isSystem ? 'readonly' : ''}>
            <button type="button" class="adm-btn adm-btn-sm" id="m-oa-copy-id">${esc(t('copy'))}</button>
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('oauthClientSecret'))}</label>
          <div class="adm-input-row">
            <input type="text" class="adm-input adm-mono" id="m-oa-secret" value="${esc(defaultSecret)}">
            <button type="button" class="adm-btn adm-btn-sm" id="m-oa-regen">${esc(t('oauthRegenerate'))}</button>
            <button type="button" class="adm-btn adm-btn-sm" id="m-oa-copy-secret">${esc(t('copy'))}</button>
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('oauthRedirectUris'))}</label>
          <textarea class="adm-textarea" id="m-oa-uris">${esc(existing?.redirectUris || '')}</textarea>
        </div>
        <div class="adm-modal-error" id="m-oa-err"></div>
        <div class="adm-modal-footer">
          <button type="button" class="adm-btn" id="m-oa-cancel">${esc(t('cancel'))}</button>
          <button type="button" class="adm-btn adm-btn-primary" id="m-oa-save">${esc(t('save'))}</button>
        </div>
      </div>
    </div>
  `;

  document.getElementById('m-oa-cancel').onclick = closeModal;
  document.getElementById('adm-modal-overlay').onclick = (e) => {
    if (e.target.id === 'adm-modal-overlay') closeModal();
  };
  document.getElementById('m-oa-copy-id').onclick = () => {
    navigator.clipboard?.writeText(document.getElementById('m-oa-id').value.trim()).catch(() => {});
  };
  document.getElementById('m-oa-copy-secret').onclick = () => {
    navigator.clipboard?.writeText(document.getElementById('m-oa-secret').value.trim()).catch(() => {});
  };
  document.getElementById('m-oa-regen').onclick = async () => {
    const gen = await api.generateOAuthCredentials();
    if (gen.ok && gen.data) {
      document.getElementById('m-oa-secret').value = gen.data.clientSecret;
    }
  };
  document.getElementById('m-oa-save').onclick = async () => {
    const errEl = document.getElementById('m-oa-err');
    errEl.textContent = '';
    const payload = {
      displayName: document.getElementById('m-oa-name').value.trim(),
      iconUrl: document.getElementById('m-oa-icon').value.trim(),
      clientId: document.getElementById('m-oa-id').value.trim(),
      clientSecret: document.getElementById('m-oa-secret').value.trim(),
      redirectUris: document.getElementById('m-oa-uris').value
    };
    const res = existing
      ? await api.updateOAuthApp(existing.id, payload)
      : await api.createOAuthApp(payload);
    if (!res.ok) {
      errEl.textContent = res.message;
      return;
    }
    closeModal();
    await loadTabData('oauth');
  };
}

function openUserModal(existing) {
  const isSelf = existing && state.user && existing.id === state.user.id;
  let adminFlag = existing ? Boolean(existing.isAdmin) : false;

  modalRoot.innerHTML = `
    <div class="adm-modal-overlay" id="adm-modal-overlay">
      <div class="adm-modal">
        <h3 class="adm-modal-title">${esc(existing ? t('accEditTitle') : t('accCreateTitle'))}</h3>
        ${existing ? `
          <div class="adm-field">
            <label class="adm-label">${esc(t('accId'))}</label>
            <input type="text" class="adm-input adm-mono" value="${esc(existing.id)}" readonly>
          </div>
          <div class="adm-field" style="display:flex; align-items:center; justify-content:space-between; gap:12px;">
            <div>
              <div class="adm-label" style="margin-bottom:0;">${esc(t('accIsAdmin'))}</div>
              ${isSelf ? `<div class="adm-hint" style="margin-top:2px;">${esc(t('accSelfDemoteHint'))}</div>` : ''}
            </div>
            <button type="button" class="notif-switch ${adminFlag ? 'active' : ''}" id="m-u-admin-sw" aria-pressed="${adminFlag}" ${isSelf ? 'disabled' : ''}></button>
          </div>
        ` : ''}
        <div class="adm-form-grid-2">
          <div class="adm-field">
            <label class="adm-label">${esc(t('accFirstName'))}</label>
            <input type="text" class="adm-input" id="m-u-first" value="${esc(existing?.firstName || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('accMiddleName'))}</label>
            <input type="text" class="adm-input" id="m-u-middle" value="${esc(existing?.middleName || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('accLastName'))}</label>
            <input type="text" class="adm-input" id="m-u-last" value="${esc(existing?.lastName || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('accBirthDate'))}</label>
            <input type="text" class="adm-input" id="m-u-birth" value="${esc(existing?.birthDate || '')}" placeholder="YYYY-MM-DD">
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(t('accGender'))}</label>
          ${renderCustomSelect(
            'm-u-gender',
            [
              { value: '', label: t('accGenderUnset') },
              { value: 'male', label: t('accGenderMale') },
              { value: 'female', label: t('accGenderFemale') },
              { value: 'other', label: t('accGenderOther') },
              { value: 'prefer_not_to_say', label: t('accGenderPreferNot') }
            ],
            existing?.gender || ''
          )}
        </div>
        <div class="adm-form-grid-2">
          <div class="adm-field">
            <label class="adm-label">${esc(t('accUsername'))}</label>
            <input type="text" class="adm-input" id="m-u-username" value="${esc(existing?.username || '')}">
          </div>
          <div class="adm-field">
            <label class="adm-label">${esc(t('accEmail'))}</label>
            <input type="email" class="adm-input" id="m-u-email" value="${esc(existing?.email || '')}">
          </div>
        </div>
        <div class="adm-field">
          <label class="adm-label">${esc(existing ? t('accPasswordEdit') : t('accPasswordCreate'))}</label>
          <input type="password" class="adm-input" id="m-u-pass">
        </div>
        <div class="adm-modal-error" id="m-u-err"></div>
        <div class="adm-modal-footer">
          <button type="button" class="adm-btn" id="m-u-cancel">${esc(t('cancel'))}</button>
          <button type="button" class="adm-btn adm-btn-primary" id="m-u-save">${esc(t('save'))}</button>
        </div>
      </div>
    </div>
  `;

  bindCustomSelect('m-u-gender');

  document.getElementById('m-u-admin-sw')?.addEventListener('click', (e) => {
    if (isSelf) return;
    adminFlag = !adminFlag;
    e.currentTarget.classList.toggle('active', adminFlag);
    e.currentTarget.setAttribute('aria-pressed', String(adminFlag));
  });

  document.getElementById('m-u-cancel').onclick = closeModal;
  document.getElementById('adm-modal-overlay').onclick = (e) => {
    if (e.target.id === 'adm-modal-overlay') closeModal();
  };

  document.getElementById('m-u-save').onclick = async () => {
    const errEl = document.getElementById('m-u-err');
    errEl.textContent = '';
    const common = {
      firstName: document.getElementById('m-u-first').value.trim(),
      middleName: document.getElementById('m-u-middle').value.trim(),
      lastName: document.getElementById('m-u-last').value.trim(),
      birthDate: document.getElementById('m-u-birth').value.trim(),
      gender: getCustomSelectValue('m-u-gender'),
      username: document.getElementById('m-u-username').value.trim(),
      email: document.getElementById('m-u-email').value.trim()
    };

    const res = existing
      ? await api.updateUser(existing.id, {
          ...common,
          newPassword: document.getElementById('m-u-pass').value,
          isAdmin: isSelf ? true : adminFlag
        })
      : await api.createUser({
          ...common,
          password: document.getElementById('m-u-pass').value
        });

    if (!res.ok) {
      errEl.textContent = res.message;
      return;
    }
    closeModal();
    await loadTabData('accounts');
  };
}

async function loadTabData(tab) {
  if (!state.user?.isAdmin) return;
  switch (tab) {
    case 'home': {
      const res = await api.getStatus();
      if (res.ok) {
        state.status = res.data;
        if (res.data?.brandName) state.brandName = res.data.brandName;
      }
      break;
    }
    case 'style': {
      const res = await api.getStyle();
      if (res.ok) state.styleData = res.data;
      break;
    }
    case 'email': {
      const res = await api.getEmailConfig();
      if (res.ok) state.emailData = res.data;
      break;
    }
    case 'policy': {
      const res = await api.getPolicy();
      if (res.ok) state.policyData = res.data;
      break;
    }
    case 'oauth': {
      const [epRes, appsRes] = await Promise.all([
        api.getOAuthEndpoints(),
        api.listOAuthApps(state.oauthSearch)
      ]);
      if (epRes.ok) state.oauthEndpoints = epRes.data;
      if (appsRes.ok) state.oauthApps = appsRes.data?.apps || [];
      break;
    }
    case 'accounts': {
      const res = await api.listUsers(state.userSearch);
      if (res.ok) state.users = res.data?.users || [];
      break;
    }
    case 'config': {
      const res = await api.getNetworkConfig();
      if (res.ok) state.networkConfig = res.data;
      break;
    }
  }
  render();
}

document.addEventListener('click', () => {
  closeAllCustomSelects();
  if (state.langMenuOpen || state.accountMenuOpen) {
    state.langMenuOpen = false;
    state.accountMenuOpen = false;
    syncOverlayStates();
  }
});

if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js', { scope: '/' }).catch(() => {});
  });
}

async function bootstrap() {
  syncThemeColorMeta();
  render();
  const me = await api.getMe();
  state.authChecked = true;

  if (me.ok && me.data?.user) {
    state.user = me.data.user;
    if (state.oauthError) {
      window.history.replaceState({}, '', '/home');
      state.oauthError = null;
    }
    if (state.user.isAdmin) {
      const initialTab = resolveRouteFromPath(window.location.pathname);
      await navigateTo(initialTab, { replace: true });
    } else {
      render();
    }
    return;
  }

  const setup = await api.getSetupStatus();
  state.hasUsers = setup.ok ? Boolean(setup.data?.hasUsers) : true;
  if (!state.hasUsers) {
    render();
    return;
  }

  if (state.oauthError) {
    render();
    return;
  }

  window.location.href = '/api/admin/v1/auth/oauth/login';
}

bootstrap();
