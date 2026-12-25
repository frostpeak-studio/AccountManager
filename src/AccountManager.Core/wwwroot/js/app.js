import {
  isPasskeySupportedClient,
  createPasskeyCredentialClient,
  getPasskeyAssertionClient
} from './webauthn.js?v=20';
import {
  LANG_STORAGE_KEY,
  SUPPORTED_LANGUAGES,
  MESSAGES,
  normalizeWebLanguage,
  resolveInitialLanguage
} from './i18n.js?v=45';
import { renderPolicyDocumentByLang, renderPolicyMarkdown } from './policy.js?v=45';

const appRoot = document.getElementById('app');
const modalRoot = document.getElementById('modal-root');

function createInitialRegisterDraft() {
  return {
    step: 0,
    policyAccepted: false,
    direction: 'next',
    firstName: '',
    middleName: '',
    lastName: '',
    birthDate: '',
    gender: '',
    under18Confirmed: false,
    email: '',
    lastSentEmail: '',
    emailCode: '',
    username: '',
    password: '',
    confirmPassword: ''
  };
}

function createInitialLoginDraft() {
  return {
    step: 1,
    direction: 'next',
    identifier: '',
    loginToken: null,
    accountDisplay: null,
    methods: {
      passkey: false,
      authenticator: false,
      password: true,
      email: false
    },
    activeMethod: 'password',
    passkeyOptions: null,
    passkeyState: 'idle',
    emailSent: false,
    methodMenuOpen: false,
    discovering: false
  };
}

let currentLang = resolveInitialLanguage();
let policyViewLang = null;
let currentUser = null;
let authChecked = false;
let sidebarOpen = false;
function getSidebarMode() {
  if (window.innerWidth < 560) return 'drawer';
  if (window.innerWidth < 960) return 'rail';
  return 'wide';
}
let lastSidebarMode = getSidebarMode();
let sidebarExpanded = lastSidebarMode === 'wide';
let langMenuOpen = false;
let accountMenuOpen = false;
let genderMenuOpen = false;
let datePickerState = {
  open: false,
  mode: 'days',
  viewYear: new Date().getFullYear(),
  viewMonth: new Date().getMonth() + 1
};
let showUnder18Modal = false;
let registerDraft = createInitialRegisterDraft();
let loginDraft = createInitialLoginDraft();
let emailCodeCooldownUntil = 0;
let emailCodeTimerId = null;
let piBirthdayDraft = { initialized: false, birthDate: '' };
let piEmailDraft = { newEmail: '', lastSentEmail: '', code: '' };
let loginChallenge = null;
let accountStepUp = { purpose: null, token: null, twoFactor: null };
let securityCache = {
  userId: null,
  overview: null,
  activity: null,
  passkeys: null,
  devices: null,
  totpSetup: null
};
const OAUTH_RETURN_STORAGE_KEY = 'fp_oauth_return_url';
const OAUTH_CONTEXT_STORAGE_KEY = 'fp_oauth_context';
const OAUTH_CONSENT_TIMEOUT_MS = 10 * 60 * 1000;
let securityLoading = false;
let securityRequestToken = 0;
let notificationsCache = null;
let notificationsLoading = false;
let notificationsRequestToken = 0;
const policyMarkdownCache = {};
let policyRequestToken = 0;
let pendingBanner = null;
let oauthAuthorizeState = {
  queryKey: null,
  loading: false,
  clientInfo: null,
  errorType: null,
  errorTitle: null,
  errorMessage: null,
  errorRedirectUrl: null,
  loadedAt: 0
};
let oauthRequestToken = 0;
let oauthConsentTimerId = null;

function savePendingOAuthReturnUrl(fullPathAndSearch) {
  try {
    sessionStorage.setItem(OAUTH_RETURN_STORAGE_KEY, fullPathAndSearch);
  } catch {

  }
}

function getPendingOAuthContext() {
  try {
    const raw = sessionStorage.getItem(OAUTH_CONTEXT_STORAGE_KEY);
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

function savePendingOAuthContext(ctx) {
  try {
    sessionStorage.setItem(OAUTH_CONTEXT_STORAGE_KEY, JSON.stringify(ctx));
    if (ctx?.returnUrl) {
      sessionStorage.setItem(OAUTH_RETURN_STORAGE_KEY, ctx.returnUrl);
    }
  } catch {

  }
}

function markPendingOAuthLoginCompleted() {
  const ctx = getPendingOAuthContext();
  if (!ctx) {
    return;
  }
  savePendingOAuthContext({
    ...ctx,
    requiresLogin: false
  });
}

function consumePendingOAuthReturnUrl() {
  try {
    const val = sessionStorage.getItem(OAUTH_RETURN_STORAGE_KEY);
    if (val) {
      sessionStorage.removeItem(OAUTH_RETURN_STORAGE_KEY);
      return val;
    }
  } catch {

  }
  return null;
}

function clearPendingOAuthReturnUrl() {
  try {
    sessionStorage.removeItem(OAUTH_RETURN_STORAGE_KEY);
  } catch {

  }
}

function clearPendingOAuthContext() {
  try {
    sessionStorage.removeItem(OAUTH_CONTEXT_STORAGE_KEY);
    sessionStorage.removeItem(OAUTH_RETURN_STORAGE_KEY);
  } catch {

  }
}

function getEffectiveUiLanguage() {
  if (window.location.pathname.toLowerCase() === '/policy') {
    const normalizedPolicyLang = normalizeWebLanguage(policyViewLang);
    if (normalizedPolicyLang) {
      return normalizedPolicyLang;
    }
  }
  return currentLang;
}

function getBrandName() {
  const raw = document.querySelector('meta[name="fp-brand"]')?.getAttribute('content')?.trim();
  return raw || 'FrostPeak';
}

function getBrandAccountTitle() {
  return `${getBrandName()} Account`;
}

function applyBrandValue(value, brandName) {
  if (brandName === 'FrostPeak' || value == null) {
    return value;
  }
  if (typeof value === 'string') {
    return value.replaceAll('FrostPeak', brandName);
  }
  if (Array.isArray(value)) {
    return value.map((item) => applyBrandValue(item, brandName));
  }
  if (typeof value === 'object') {
    const out = {};
    for (const [k, v] of Object.entries(value)) {
      out[k] = applyBrandValue(v, brandName);
    }
    return out;
  }
  return value;
}

function t(key) {
  const lang = getEffectiveUiLanguage();
  const raw = MESSAGES[lang]?.[key] ?? MESSAGES['en-US'][key] ?? key;
  return applyBrandValue(raw, getBrandName());
}

function resolveApiError(payload, fallbackKey) {
  const lang = getEffectiveUiLanguage();
  if (lang === 'zh-CN') {
    return payload?.message || t(fallbackKey);
  }

  const code = payload?.code;
  if (code === 'EMAIL_CODE_COOLDOWN') {
    const seconds = payload?.data?.retryAfterSeconds ?? 60;
    return t('errEmailCooldown').replace('{seconds}', String(seconds));
  }
  return MESSAGES[lang]?.apiErrors?.[code] || MESSAGES['en-US'].apiErrors?.[code] || t(fallbackKey);
}

function registerServiceWorker() {
  if (!('serviceWorker' in navigator)) {
    return;
  }

  const isLocalHost =
    window.location.hostname === 'localhost' ||
    window.location.hostname === '127.0.0.1';
  if (window.location.protocol !== 'https:' && !isLocalHost) {
    return;
  }

  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch(() => {});
  });
}

function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

async function apiRequest(url, options = {}) {
  const { timeoutMs = 15000, ...fetchOptions } = options;
  const controller = new AbortController();
  const timeoutId = window.setTimeout(() => controller.abort(), timeoutMs);

  let response;
  try {
    response = await fetch(url, {
      credentials: 'same-origin',
      signal: controller.signal,
      headers: {
        'Content-Type': 'application/json',
        ...(fetchOptions.headers ?? {})
      },
      ...fetchOptions
    });
  } catch (err) {
    if (err && err.name === 'AbortError') {
      return {
        ok: false,
        status: 408,
        payload: {
          success: false,
          code: 'REQUEST_TIMEOUT',
          message: t('errRequestTimeout')
        }
      };
    }
    throw err;
  } finally {
    window.clearTimeout(timeoutId);
  }

  let payload = null;
  try {
    payload = await response.json();
  } catch {
    payload = null;
  }

  if (!response.ok && !payload) {
    payload = {
      success: false,
      code: response.status === 401 ? 'UNAUTHORIZED' : 'SERVER_ERROR',
      message: response.status === 401 ? t('errSessionTimedOutRelogin') : t('errServerError')
    };
  }

  return { ok: response.ok, status: response.status, payload };
}

async function ensureAuthLoaded() {
  if (authChecked) {
    return currentUser;
  }

  try {
    const res = await apiRequest('/api/v1/auth/me', { method: 'GET' });
    currentUser = res.ok && res.payload?.success ? res.payload.data.user : null;
  } catch {
    currentUser = null;
  } finally {
    authChecked = true;
  }

  return currentUser;
}

function navigate(path) {
  const cleanTarget = path.split('?')[0].toLowerCase();
  if (cleanTarget === '/information-control/delete-account' && currentUser?.isAdmin) {
    openAdminDeleteBlockedModal();
    return;
  }

  if (window.location.pathname + window.location.search !== path) {
    window.history.pushState({}, '', path);
  }
  sidebarOpen = false;
  langMenuOpen = false;
  accountMenuOpen = false;
  genderMenuOpen = false;
  datePickerState.open = false;
  datePickerState.mode = 'days';
  showUnder18Modal = false;
  if (path.startsWith('/register')) {
    registerDraft = createInitialRegisterDraft();
    const now = new Date();
    datePickerState.viewYear = now.getFullYear();
    datePickerState.viewMonth = now.getMonth() + 1;
  }
  const normalizedTarget = path.toLowerCase();
  if (normalizedTarget !== '/login') {
    loginChallenge = null;
    loginDraft = createInitialLoginDraft();
    if (getPendingOAuthContext()?.mode === 'internal_stepup') {
      clearPendingOAuthContext();
    }
  }
  if (normalizedTarget !== '/security/authenticator') {
    securityCache.totpSetup = null;
  }
  if (normalizedTarget !== '/personal-info/birthday') {
    piBirthdayDraft = { initialized: false, birthDate: '' };
  }
  if (normalizedTarget !== '/personal-info/email/edit') {
    piEmailDraft = { newEmail: '', lastSentEmail: '', code: '' };
  }
  if (normalizedTarget !== '/security/password' && normalizedTarget !== '/information-control/delete-account') {
    accountStepUp = { purpose: null, token: null, twoFactor: null };
  }
  window.scrollTo(0, 0);
  render();
}

function getTodayDateString() {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function calculateAge(birthDateStr) {
  const parts = birthDateStr.split('-').map(Number);
  if (parts.length !== 3 || parts.some(Number.isNaN)) {
    return null;
  }

  const [year, month, day] = parts;
  const now = new Date();
  let age = now.getFullYear() - year;
  const currentMonth = now.getMonth() + 1;
  const currentDay = now.getDate();

  if (currentMonth < month || (currentMonth === month && currentDay < day)) {
    age -= 1;
  }

  return age;
}

function formatUserDisplayName(user) {
  if (!user) {
    return '';
  }

  const fullName = [user.firstName, user.middleName, user.lastName].filter(Boolean).join(' ').trim();
  return fullName || user.username || user.email || user.id;
}

function formatGenderLabel(genderCode) {
  switch (genderCode) {
    case 'male':
      return t('genderMale');
    case 'female':
      return t('genderFemale');
    case 'other':
      return t('genderOther');
    case 'prefer_not_to_say':
      return t('genderPreferNot');
    default:
      return '-';
  }
}

function renderLanguageSwitcher() {
  const activeLang = getEffectiveUiLanguage();
  return `
    <div class="header-dropdown-wrap ${langMenuOpen ? 'active' : ''}" id="lang-switcher">
      <button type="button" class="icon-square-btn" id="lang-btn" aria-label="${escapeHtml(t('languageAria'))}" aria-expanded="${langMenuOpen ? 'true' : 'false'}">
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <circle cx="12" cy="12" r="9" />
          <ellipse cx="12" cy="12" rx="4.2" ry="9" />
          <line x1="3.6" y1="9" x2="20.4" y2="9" />
          <line x1="3.6" y1="15" x2="20.4" y2="15" />
        </svg>
      </button>
      <div class="header-dropdown" role="menu">
        ${SUPPORTED_LANGUAGES.map(
          (item) => `
            <button type="button"
                    class="dropdown-item-btn ${activeLang === item.code ? 'selected' : ''}"
                    data-lang="${item.code}"
                    role="menuitem">
              ${item.label}
            </button>
          `
        ).join('')}
      </div>
    </div>
  `;
}

function renderAccountMenu() {
  if (!currentUser) {
    return '';
  }

  const primaryName = currentUser.username || formatUserDisplayName(currentUser);
  const subLabel = currentUser.email || '-';

  return `
    <div class="header-dropdown-wrap ${accountMenuOpen ? 'active' : ''}" id="account-switcher">
      <button type="button" class="icon-square-btn" id="account-btn" aria-label="${escapeHtml(t('accountMenuAria'))}" aria-expanded="${accountMenuOpen ? 'true' : 'false'}">
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
          <circle cx="12" cy="8" r="4" />
          <path d="M4.5 20c0-3.7 3.4-6.2 7.5-6.2s7.5 2.5 7.5 6.2" />
        </svg>
      </button>
      <div class="header-dropdown account-dropdown" role="menu">
        <div class="account-dropdown-header">
          <div class="account-dropdown-name">${escapeHtml(primaryName)}</div>
          <div class="account-dropdown-sub">${escapeHtml(subLabel)}</div>
        </div>
        <button type="button" class="dropdown-item-btn danger" id="menu-logout-btn" role="menuitem">
          ${escapeHtml(t('logoutCurrentMenu'))}
        </button>
      </div>
    </div>
  `;
}

function svgIdCardIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <rect x="2.5" y="4.5" width="19" height="15" rx="1" />
      <circle cx="8.5" cy="10.2" r="2.1" />
      <path d="M5.2 15.8c.5-1.7 1.8-2.6 3.3-2.6s2.8.9 3.3 2.6" />
      <line x1="14" y1="9.5" x2="18.5" y2="9.5" />
      <line x1="14" y1="13" x2="18.5" y2="13" />
    </svg>
  `;
}

function svgUserIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="12" cy="8" r="3.8" />
      <path d="M4.8 19.8c0-3.5 3.2-6 7.2-6s7.2 2.5 7.2 6" />
    </svg>
  `;
}

function svgMailIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <rect x="3" y="5" width="18" height="14" rx="1" />
      <path d="M3.5 6l8.5 6.8L20.5 6" />
    </svg>
  `;
}

function svgBirthdayCakeIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <line x1="12" y1="3" x2="12" y2="6.5" />
      <rect x="6" y="9" width="12" height="4" />
      <rect x="4" y="13" width="16" height="7" />
      <line x1="12" y1="6.5" x2="12" y2="9" />
    </svg>
  `;
}

function svgGlobeIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="12" cy="12" r="9" />
      <ellipse cx="12" cy="12" rx="4.2" ry="9" />
      <line x1="3.6" y1="9" x2="20.4" y2="9" />
      <line x1="3.6" y1="15" x2="20.4" y2="15" />
    </svg>
  `;
}

function svgPasswordDotsIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true">
      <line x1="4" y1="16.5" x2="20" y2="16.5" />
      <line x1="6.5" y1="8.5" x2="6.5" y2="12.5" />
      <line x1="4.8" y1="9.5" x2="8.2" y2="11.5" />
      <line x1="8.2" y1="9.5" x2="4.8" y2="11.5" />
      <line x1="12" y1="8.5" x2="12" y2="12.5" />
      <line x1="10.3" y1="9.5" x2="13.7" y2="11.5" />
      <line x1="13.7" y1="9.5" x2="10.3" y2="11.5" />
      <line x1="17.5" y1="8.5" x2="17.5" y2="12.5" />
      <line x1="15.8" y1="9.5" x2="19.2" y2="11.5" />
      <line x1="19.2" y1="9.5" x2="15.8" y2="11.5" />
    </svg>
  `;
}

function svgLogoutIcon(size = 18) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M10 4H5v16h5" />
      <path d="M14 8l4 4-4 4" />
      <line x1="9" y1="12" x2="18" y2="12" />
    </svg>
  `;
}

function svgChevronRight(size = 18) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="square" aria-hidden="true">
      <path d="M9 6l6 6-6 6" />
    </svg>
  `;
}

function svgBackArrow(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="square" aria-hidden="true">
      <line x1="19" y1="12" x2="5" y2="12" />
      <path d="M11 6l-6 6 6 6" />
    </svg>
  `;
}

function svgUsersGroupIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="9.5" cy="8.5" r="3" />
      <path d="M3.5 18.5c0-3 2.7-5 6-5s6 2 6 5" />
      <circle cx="16.5" cy="9.5" r="2.3" />
      <path d="M16.5 13.8c2.2.2 4 1.8 4 4.2" />
    </svg>
  `;
}

function svgEyeIcon(isVisible, size = 18) {
  if (isVisible) {
    return `
      <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
        <path d="M3 3l18 18" />
        <path d="M10.6 10.6a2 2 0 0 0 2.8 2.8" />
        <path d="M9.9 5.2A10.3 10.3 0 0 1 12 5c6.5 0 10 7 10 7a16.8 16.8 0 0 1-3.3 4.3" />
        <path d="M6.6 6.6C4 8.5 2 12 2 12s3.5 7 10 7a9.9 9.9 0 0 0 4.5-1.1" />
      </svg>
    `;
  }
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7-10-7-10-7z" />
      <circle cx="12" cy="12" r="2.8" />
    </svg>
  `;
}

function formatBirthdayDisplay(birthDate) {
  if (!birthDate) {
    return '-';
  }
  const parts = String(birthDate).split('-').map(Number);
  if (parts.length !== 3 || parts.some(Number.isNaN)) {
    return birthDate;
  }
  const [year, month, day] = parts;
  const lang = getEffectiveUiLanguage();
  try {
    return new Intl.DateTimeFormat(lang, {
      year: 'numeric',
      month: 'short',
      day: 'numeric'
    }).format(new Date(year, month - 1, day));
  } catch {
    return `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
  }
}

function svgShieldIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M12 3l7.5 3v5.8c0 4.6-3.2 8.6-7.5 9.8-4.3-1.2-7.5-5.2-7.5-9.8V6L12 3z" />
    </svg>
  `;
}

function svgShieldLockIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M12 3l7.5 3v5.8c0 4.6-3.2 8.6-7.5 9.8-4.3-1.2-7.5-5.2-7.5-9.8V6L12 3z" />
      <circle cx="12" cy="11.2" r="1.5" />
      <path d="M12 12.7v2.6" />
    </svg>
  `;
}

function svgBellIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" />
      <path d="M13.73 21a2 2 0 0 1-3.46 0" />
    </svg>
  `;
}

function svgPasskeyIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="9" cy="8.5" r="3.2" />
      <path d="M3.5 19c0-3 2.5-5 5.5-5s5.5 2 5.5 5" />
      <circle cx="17.5" cy="10" r="2.2" />
      <path d="M17.5 12.2V19M17.5 16h2.2" />
    </svg>
  `;
}

function svgQrIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="square" aria-hidden="true">
      <rect x="3.5" y="3.5" width="6.5" height="6.5" />
      <rect x="14" y="3.5" width="6.5" height="6.5" />
      <rect x="3.5" y="14" width="6.5" height="6.5" />
      <rect x="14" y="14" width="2.8" height="2.8" />
      <path d="M18.2 14v2.8H20.5M14 20.5h3.5M19.8 19.8h.7" />
    </svg>
  `;
}

function svgLaptopIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="square" aria-hidden="true">
      <rect x="4" y="5" width="16" height="11" />
      <line x1="2" y1="19" x2="22" y2="19" />
    </svg>
  `;
}

function svgPhoneIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="square" aria-hidden="true">
      <rect x="7" y="3" width="10" height="18" />
      <line x1="11" y1="17.5" x2="13" y2="17.5" />
    </svg>
  `;
}

function svgPencilIcon(size = 16) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M14.5 4.5l5 5L8 21H3v-5L14.5 4.5z" />
    </svg>
  `;
}

function svgTrashIcon(size = 16) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M4 7h16" />
      <path d="M9 7V4h6v3" />
      <path d="M6.5 7l1 13h9l1-13" />
    </svg>
  `;
}

function svgInfoControlIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="12" cy="12" r="9" />
      <line x1="12" y1="11" x2="12" y2="16" />
      <circle cx="12" cy="7.5" r="0.8" fill="currentColor" />
    </svg>
  `;
}

function svgDocumentIcon(size = 20) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path d="M7 3.5h7l4 4V20a1 1 0 0 1-1 1H7a1 1 0 0 1-1-1V4.5a1 1 0 0 1 1-1z" />
      <path d="M14 3.5v4h4" />
      <line x1="9.5" y1="12" x2="14.5" y2="12" />
      <line x1="9.5" y1="16" x2="14.5" y2="16" />
    </svg>
  `;
}

function svgCheckCircleIcon(size = 14) {
  return `
    <svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <circle cx="12" cy="12" r="9.5" />
      <path d="M8.5 12.2l2.3 2.4 4.8-5" />
    </svg>
  `;
}

function svgDeviceTypeIcon(deviceType, size = 20) {
  switch (deviceType) {
    case 'Android':
    case 'iPhone':
    case 'HUAWEI':
      return svgPhoneIcon(size);
    default:
      return svgLaptopIcon(size);
  }
}

function formatShortDate(isoText) {
  if (!isoText) {
    return '-';
  }
  const date = new Date(isoText);
  if (Number.isNaN(date.getTime())) {
    return String(isoText);
  }
  const lang = getEffectiveUiLanguage();
  try {
    return new Intl.DateTimeFormat(lang, {
      month: 'short',
      day: 'numeric'
    }).format(date);
  } catch {
    return `${date.getMonth() + 1}-${date.getDate()}`;
  }
}

function formatDateTimeDisplay(isoText) {
  if (!isoText) {
    return '-';
  }
  const date = new Date(isoText);
  if (Number.isNaN(date.getTime())) {
    return String(isoText);
  }
  const lang = getEffectiveUiLanguage();
  try {
    return new Intl.DateTimeFormat(lang, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hour12: false
    }).format(date);
  } catch {
    const hh = String(date.getHours()).padStart(2, '0');
    const mm = String(date.getMinutes()).padStart(2, '0');
    return `${date.getFullYear()}-${date.getMonth() + 1}-${date.getDate()} ${hh}:${mm}`;
  }
}

function formatSecurityEventTitle(ev) {
  const templates = t('secEventTitles') || {};
  const tpl = templates[ev?.eventType] || ev?.eventType || '-';
  const deviceLabel = ev?.deviceType || 'Unknown';
  const detailLabel = ev?.detail || '-';
  return tpl
    .replaceAll('{device}', deviceLabel)
    .replaceAll('{detail}', detailLabel);
}

function formatPreferredLanguageLabel(langCode) {
  const matched = SUPPORTED_LANGUAGES.find((item) => item.code === langCode);
  return matched ? matched.label : (langCode || '-');
}

function renderHeader(showSidebar, { hideAccountMenu = false, hideHamburger = false } = {}) {
  return `
    <header class="app-header">
      <div class="header-left">
        ${
          showSidebar && !hideHamburger
            ? `<button type="button" class="hamburger-btn" id="hamburger-btn" aria-label="${escapeHtml(t('openMenuAria'))}">
                 <span class="hamburger-line"></span>
                 <span class="hamburger-line"></span>
                 <span class="hamburger-line"></span>
               </button>`
            : ''
        }
        <span class="brand-link">${escapeHtml(getBrandAccountTitle())}</span>
      </div>
      <div class="header-right">
        ${showSidebar ? '' : renderLanguageSwitcher()}
        ${hideAccountMenu ? '' : renderAccountMenu()}
      </div>
    </header>
  `;
}

function renderSidebar() {
  const currentPath = window.location.pathname.toLowerCase();
  const isPersonalInfo = currentPath === '/personal-info' || currentPath.startsWith('/personal-info/');
  const isSecurity = currentPath === '/security' || currentPath.startsWith('/security/');
  const isNotifications = currentPath === '/notifications' || currentPath.startsWith('/notifications/');
  const isInfoControl =
    currentPath === '/information-control' || currentPath.startsWith('/information-control/');
  return `
    <div class="sidebar-overlay ${sidebarOpen ? 'active' : ''}" id="sidebar-overlay"></div>
    <aside class="sidebar-menu ${sidebarOpen ? 'active' : ''} ${sidebarExpanded ? 'expanded' : ''}" id="sidebar-menu">
      <ul class="menu-list">
        <li>
          <a href="/personal-info" class="menu-link-base ${isPersonalInfo ? 'menu-item-active' : ''}" title="${escapeHtml(t('menuOverview'))}" data-link>
            ${svgIdCardIcon(18)}
            <span>${escapeHtml(t('menuOverview'))}</span>
          </a>
        </li>
        <li>
          <a href="/security" class="menu-link-base ${isSecurity ? 'menu-item-active' : ''}" title="${escapeHtml(t('menuSecurity'))}" data-link>
            ${svgShieldLockIcon(18)}
            <span>${escapeHtml(t('menuSecurity'))}</span>
          </a>
        </li>
        <li>
          <a href="/notifications" class="menu-link-base ${isNotifications ? 'menu-item-active' : ''}" title="${escapeHtml(t('menuNotifications'))}" data-link>
            ${svgBellIcon(18)}
            <span>${escapeHtml(t('menuNotifications'))}</span>
          </a>
        </li>
        <li>
          <a href="/information-control" class="menu-link-base ${isInfoControl ? 'menu-item-active' : ''}" title="${escapeHtml(t('menuInfoControl'))}" data-link>
            ${svgInfoControlIcon(18)}
            <span>${escapeHtml(t('menuInfoControl'))}</span>
          </a>
        </li>
      </ul>
    </aside>
  `;
}

function renderOAuthAppIcon(iconUrl, appName) {
  if (!iconUrl) {
    return '';
  }

  return `<div class="oauth-app-icon-wrap">
            <img class="oauth-app-icon" src="${escapeHtml(iconUrl)}" alt="${escapeHtml(appName)}" width="64" height="64" decoding="async" onerror="this.parentElement.style.display='none'" />
          </div>`;
}

function getAvailableLoginMethodItems() {
  const items = [];
  if (loginDraft.methods.passkey && isPasskeySupportedClient()) {
    items.push({ key: 'passkey', label: t('loginMethodPasskey') });
  }
  if (loginDraft.methods.authenticator) {
    items.push({ key: 'authenticator', label: t('loginMethodAuthenticator') });
  }
  items.push({ key: 'password', label: t('loginMethodPassword') });
  if (loginDraft.methods.email) {
    items.push({ key: 'email', label: t('loginMethodEmail') });
  }
  return items;
}

function renderLoginCardInner(animateStep = true) {
  const oauthCtx = getPendingOAuthContext();
  const isOAuthFlow = Boolean(oauthCtx && oauthCtx.requiresLogin);
  const isReauthMode = Boolean(isOAuthFlow && oauthCtx.reauthMode);
  const lockedHint = isOAuthFlow && oauthCtx.strictUserLock && oauthCtx.hint ? oauthCtx.hint : null;
  const appName = oauthCtx?.clientInfo?.displayName || '';
  const iconUrl = isOAuthFlow ? oauthCtx?.clientInfo?.iconUrl : null;
  const iconMarkup = renderOAuthAppIcon(iconUrl, appName);
  const slideClass = animateStep
    ? (loginDraft.direction === 'prev' ? 'slide-prev' : 'slide-next')
    : '';

  if (loginChallenge) {
    const isEmail = loginChallenge.method === 'email';
    const subtitle = isEmail
      ? t('login2FaEmailSubtitle').replace('{email}', loginChallenge.maskedEmail || '')
      : t('login2FaTotpSubtitle');
    const remainingSeconds = getRemainingEmailCooldownSeconds();
    const resendLabel = remainingSeconds > 0 ? `${t('resendLinkText')} (${remainingSeconds}s)` : t('resendLinkText');

    return `
      <div class="card-top-bar">
        <button type="button" class="step-back-btn" id="login-2fa-back-btn">
          <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="square" aria-hidden="true">
            <path d="M15 18L9 12L15 6" />
          </svg>
          <span>${escapeHtml(t('stepBack'))}</span>
        </button>
      </div>
      <div class="step-viewport">
        <div class="step-panel ${slideClass}">
          ${iconMarkup}
          <h1>${escapeHtml(t('login2FaTitle'))}</h1>
          <p class="sec-login-2fa-hint">${escapeHtml(subtitle)}</p>

          <div id="status-banner" class="status-banner"></div>

          <form id="login-2fa-form" novalidate>
            <div class="form-group">
              <h3>${escapeHtml(t('login2FaCodeLabel'))}</h3>
              <input type="text" id="login-2fa-code" class="form-input" maxlength="6" inputmode="numeric" placeholder="${escapeHtml(t('login2FaCodePlaceholder'))}" autocomplete="one-time-code" />
            </div>

            ${
              isEmail
                ? `<div class="resend-hint">
                     ${escapeHtml(t('resendPrefix'))}<button type="button" class="inline-resend-link" id="login-2fa-resend-link" ${remainingSeconds > 0 ? 'disabled' : ''}>${escapeHtml(resendLabel)}</button>
                   </div>`
                : '<div class="h20"></div>'
            }

            <button type="submit" class="btn-submit" id="login-2fa-submit-btn">${escapeHtml(t('login2FaSubmitBtn'))}</button>
          </form>
        </div>
      </div>
    `;
  }

  const titleText = isReauthMode ? t('oauthReauthTitle') : getBrandAccountTitle();
  const subtitleText = isReauthMode
    ? t('oauthReauthSubtitle').replace('{app}', appName || getBrandName())
    : t('loginSubtitle');

  if (loginDraft.step === 2 && loginDraft.loginToken) {
    const accountInfo = lockedHint || loginDraft.accountDisplay;
    const methodItems = getAvailableLoginMethodItems();
    const activeMethod = loginDraft.activeMethod;
    const remainingSeconds = getRemainingEmailCooldownSeconds();
    const resendLabel = remainingSeconds > 0 ? `${t('resendLinkText')} (${remainingSeconds}s)` : t('resendLinkText');

    let middleContent = '';
    if (activeMethod === 'passkey') {
      const promptKey =
        loginDraft.passkeyState === 'pending'
          ? 'loginPasskeyPendingPrompt'
          : loginDraft.passkeyState === 'failed'
            ? 'loginPasskeyRetryPrompt'
            : 'loginPasskeyPrompt';
      middleContent = `<div class="login-method-prompt">${escapeHtml(t(promptKey))}</div>`;
    } else if (activeMethod === 'authenticator') {
      middleContent = `
        <p class="sec-login-2fa-hint">${escapeHtml(t('loginAuthCodePrompt'))}</p>
        <div class="form-group">
          <h3>${escapeHtml(t('login2FaCodeLabel'))}</h3>
          <input type="text" id="login-auth-code" class="form-input" maxlength="6" inputmode="numeric" placeholder="${escapeHtml(t('login2FaCodePlaceholder'))}" autocomplete="one-time-code" />
        </div>
      `;
    } else if (activeMethod === 'email') {
      const maskedEmail = accountInfo?.email || '';
      const emailPrompt = t('loginEmailCodePrompt').replace('{email}', maskedEmail);
      middleContent = `
        <p class="sec-login-2fa-hint">${escapeHtml(emailPrompt)}</p>
        <div class="form-group">
          <h3>${escapeHtml(t('login2FaCodeLabel'))}</h3>
          <input type="text" id="login-email-code" class="form-input" maxlength="6" inputmode="numeric" placeholder="${escapeHtml(t('login2FaCodePlaceholder'))}" autocomplete="one-time-code" />
        </div>
        <div class="resend-hint">
          ${escapeHtml(t('resendPrefix'))}<button type="button" class="inline-resend-link" id="login-email-resend-link" ${remainingSeconds > 0 ? 'disabled' : ''}>${escapeHtml(resendLabel)}</button>
        </div>
      `;
    } else {
      middleContent = `
        <div class="form-group">
          <h3>${escapeHtml(t('passwordLabel'))}</h3>
          ${renderPasswordInputWithToggle('login-password', t('passwordPlaceholder'), 'current-password')}
        </div>
      `;
    }

    const actionsHtml = `
      <div class="login-step2-actions">
        <div class="login-method-wrap ${loginDraft.methodMenuOpen ? 'active' : ''}" id="login-method-menu-wrap">
          <button type="button" class="btn-outline" id="login-try-another-btn" aria-expanded="${loginDraft.methodMenuOpen ? 'true' : 'false'}">
            ${escapeHtml(t('loginTryAnotherBtn'))}
          </button>
          <div class="login-method-dropdown" role="menu">
            ${methodItems
              .map(
                (item) => `
                  <button type="button"
                          class="dropdown-item-btn ${item.key === activeMethod ? 'selected' : ''}"
                          data-login-method="${escapeHtml(item.key)}"
                          role="menuitem">
                    ${escapeHtml(item.label)}
                  </button>
                `
              )
              .join('')}
          </div>
        </div>
        <button type="${activeMethod === 'passkey' ? 'button' : 'submit'}"
                class="btn-submit"
                id="login-continue-btn"
                ${activeMethod === 'passkey' && loginDraft.passkeyState === 'pending' ? 'disabled' : ''}>
          ${escapeHtml(t('loginContinueBtn'))}
        </button>
      </div>
    `;

    return `
      ${
        !lockedHint
          ? `<div class="card-top-bar">
               <button type="button" class="step-back-btn" id="login-step2-back-btn">
                 <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="square" aria-hidden="true">
                   <path d="M15 18L9 12L15 6" />
                 </svg>
                 <span>${escapeHtml(t('stepBack'))}</span>
               </button>
             </div>`
          : ''
      }
      <div class="step-viewport">
        <div class="step-panel ${slideClass}">
          ${iconMarkup}
          <h1>${escapeHtml(titleText)}</h1>
          <p>${escapeHtml(subtitleText)}</p>

          ${
            accountInfo
              ? `<div class="oauth-account-chip oauth-account-chip--compact">
                   ${lockedHint ? `<div class="oauth-account-chip-label">${escapeHtml(t('oauthReauthAccountLabel'))}</div>` : ''}
                   <div class="oauth-account-name">${escapeHtml(accountInfo.displayName || '-')}</div>
                   ${accountInfo.email ? `<div class="oauth-account-email">${escapeHtml(accountInfo.email)}</div>` : ''}
                 </div>`
              : ''
          }

          <div id="status-banner" class="status-banner"></div>

          ${
            activeMethod === 'passkey'
              ? `${middleContent}${actionsHtml}`
              : `<form id="login-step2-form" novalidate>${middleContent}${actionsHtml}</form>`
          }

          ${
            isReauthMode
              ? `<div class="h20"></div><button type="button" class="btn-outline" id="oauth-reauth-cancel-btn">${escapeHtml(t('oauthCancelBtn'))}</button>`
              : ''
          }
        </div>
      </div>
    `;
  }

  let noticeMessage = '';
  if (isOAuthFlow && !isReauthMode && appName) {
    if (oauthCtx.reauthReason === 'max_age') {
      noticeMessage = t('oauthMaxAgeNotice').replace('{app}', appName);
    } else if (oauthCtx.reauthReason === 'account_mismatch') {
      noticeMessage = t('oauthAccountMismatchNotice').replace('{app}', appName);
    } else if (oauthCtx.reauthReason === 'prompt_login' || oauthCtx.reauthReason === 'prompt_select_account') {
      noticeMessage = t('oauthPromptLoginNotice').replace('{app}', appName);
    }
  }

  const prefillIdentifier =
    loginDraft.identifier || (!lockedHint && isOAuthFlow && oauthCtx?.hint?.identifier ? oauthCtx.hint.identifier : '');

  return `
    <div class="step-viewport">
      <div class="step-panel ${slideClass}">
        ${iconMarkup}
        <h1>${escapeHtml(titleText)}</h1>
        <p>${escapeHtml(subtitleText)}</p>

        ${noticeMessage ? `<div class="oauth-reauth-notice">${escapeHtml(noticeMessage)}</div>` : ''}

        ${
          lockedHint
            ? `<div class="oauth-account-chip oauth-account-chip--compact">
                 <div class="oauth-account-chip-label">${escapeHtml(t('oauthReauthAccountLabel'))}</div>
                 <div class="oauth-account-name">${escapeHtml(lockedHint.displayName || '-')}</div>
                 ${lockedHint.email ? `<div class="oauth-account-email">${escapeHtml(lockedHint.email)}</div>` : ''}
               </div>`
            : ''
        }

        <div id="status-banner" class="status-banner"></div>

        <form id="login-step1-form" novalidate>
          ${
            lockedHint
              ? ''
              : `<div class="form-group">
                   <h3>${escapeHtml(t('loginIdentifierLabel'))}</h3>
                   <input type="text" id="login-identifier" class="form-input" value="${escapeHtml(prefillIdentifier)}" placeholder="${escapeHtml(t('loginIdentifierPlaceholder'))}" autocomplete="username" />
                 </div>
                 <div class="h20"></div>`
          }

          <button type="submit" class="btn-submit" id="login-submit-btn" ${loginDraft.discovering ? 'disabled' : ''}>
            ${escapeHtml(isReauthMode ? t('oauthReauthContinueBtn') : t('loginSubmit'))}
          </button>
        </form>

        <div class="h20"></div>
        ${
          isReauthMode
            ? `<button type="button" class="btn-outline" id="oauth-reauth-cancel-btn">${escapeHtml(t('oauthCancelBtn'))}</button>`
            : `<a href="/register" class="btn-outline" data-link>${escapeHtml(t('goRegister'))}</a>`
        }
      </div>
    </div>
  `;
}

function renderLoginView() {
  const oauthCtx = getPendingOAuthContext();
  const isReauthMode = Boolean(oauthCtx && oauthCtx.requiresLogin && oauthCtx.reauthMode);
  return `
    ${renderHeader(false, { hideAccountMenu: isReauthMode })}
    <main class="page-main">
      <div class="login-container page-enter" id="login-card-container">
        ${renderLoginCardInner(false)}
      </div>
    </main>
  `;
}

function renderRegisterStepContent(animateStep = true) {
  const step = registerDraft.step;
  const slideClass = animateStep
    ? (registerDraft.direction === 'prev' ? 'slide-prev' : 'slide-next')
    : '';
  const genderOptions = [
    { value: 'male', label: t('genderMale') },
    { value: 'female', label: t('genderFemale') },
    { value: 'other', label: t('genderOther') },
    { value: 'prefer_not_to_say', label: t('genderPreferNot') }
  ];
  const selectedGenderLabel =
    genderOptions.find((item) => item.value === registerDraft.gender)?.label || t('genderPlaceholder');

  if (step === 0) {
    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('regConsentTitle'))}</h1>
        <p>${escapeHtml(t('regConsentSubtitle'))}</p>
        <div class="reg-policy-scroll" id="policy-doc-body">
          ${renderPolicyDocumentHtml()}
        </div>
        <button type="button" class="btn-submit" id="register-consent-agree-btn">${escapeHtml(t('regConsentAgreeBtn'))}</button>
        <div class="h20"></div>
        <button type="button" class="btn-outline" id="register-consent-decline-btn">${escapeHtml(t('regConsentDeclineBtn'))}</button>
      </div>
    `;
  }

  if (step === 1) {
    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('step1Title'))}</h1>
        <p>${escapeHtml(t('step1Subtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <form id="register-step1-form" novalidate>
          <div class="form-group">
            <h3>${escapeHtml(t('firstNameLabel'))}</h3>
            <input type="text" id="reg-first-name" class="form-input" value="${escapeHtml(registerDraft.firstName)}" placeholder="${escapeHtml(t('firstNamePlaceholder'))}" autocomplete="given-name" />
          </div>
          <div class="form-group">
            <h3>${escapeHtml(t('middleNameLabel'))}</h3>
            <input type="text" id="reg-middle-name" class="form-input" value="${escapeHtml(registerDraft.middleName)}" placeholder="${escapeHtml(t('middleNamePlaceholder'))}" autocomplete="additional-name" />
          </div>
          <div class="form-group">
            <h3>${escapeHtml(t('lastNameLabel'))}</h3>
            <input type="text" id="reg-last-name" class="form-input" value="${escapeHtml(registerDraft.lastName)}" placeholder="${escapeHtml(t('lastNamePlaceholder'))}" autocomplete="family-name" />
          </div>
          <div class="h20"></div>
          <button type="submit" class="btn-submit">${escapeHtml(t('nextStep'))}</button>
        </form>
        <div class="h20"></div>
        <a href="/login" class="btn-outline" data-link>${escapeHtml(t('backToLogin'))}</a>
      </div>
    `;
  }

  if (step === 2) {
    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('step2Title'))}</h1>
        <p>${escapeHtml(t('step2Subtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <form id="register-step2-form" novalidate>
          <div class="form-group">
            <h3>${escapeHtml(t('birthDateLabel'))}</h3>
            ${renderCustomDatePicker()}
          </div>
          <div class="form-group">
            <h3>${escapeHtml(t('genderLabel'))}</h3>
            <div class="custom-select-wrap ${genderMenuOpen ? 'active' : ''}" id="gender-select-wrap">
              <div class="select-trigger ${registerDraft.gender ? '' : 'placeholder'}" id="gender-select-trigger">
                ${escapeHtml(selectedGenderLabel)}
              </div>
              <div class="select-options" id="gender-select-options">
                ${genderOptions
                  .map(
                    (opt) => `
                      <div class="select-option ${registerDraft.gender === opt.value ? 'selected' : ''}" data-gender="${opt.value}">
                        ${escapeHtml(opt.label)}
                      </div>
                    `
                  )
                  .join('')}
              </div>
            </div>
          </div>
          <div class="h20"></div>
          <button type="submit" class="btn-submit">${escapeHtml(t('nextStep'))}</button>
        </form>
      </div>
    `;
  }

  if (step === 3) {
    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('step3Title'))}</h1>
        <p>${escapeHtml(t('step3Subtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <form id="register-step3-form" novalidate>
          <div class="form-group">
            <h3>${escapeHtml(t('emailLabelRequired'))}</h3>
            <input type="email" id="reg-email" class="form-input" value="${escapeHtml(registerDraft.email)}" placeholder="${escapeHtml(t('emailPlaceholderRequired'))}" autocomplete="email" />
          </div>
          <div class="form-group">
            <h3>${escapeHtml(t('usernameLabelOptional'))}</h3>
            <input type="text" id="reg-username" class="form-input" value="${escapeHtml(registerDraft.username)}" placeholder="${escapeHtml(t('usernamePlaceholderOptional'))}" autocomplete="username" />
          </div>
          <div class="h20"></div>
          <button type="submit" class="btn-submit" id="step3-next-btn">${escapeHtml(t('nextStep'))}</button>
        </form>
      </div>
    `;
  }

  if (step === 4) {
    const remainingSeconds = getRemainingEmailCooldownSeconds();
    const resendLabel = remainingSeconds > 0
      ? `${t('resendLinkText')} (${remainingSeconds}s)`
      : t('resendLinkText');

    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('verifyEmailTitle'))}</h1>
        <p>${escapeHtml(t('verifyEmailSubtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <form id="register-step4-verify-form" novalidate>
          <div class="form-group">
            <h3>${escapeHtml(t('emailCodeLabel'))}</h3>
            <input type="text" id="reg-email-code" class="form-input" maxlength="6" inputmode="numeric" value="${escapeHtml(registerDraft.emailCode)}" placeholder="${escapeHtml(t('emailCodePlaceholder'))}" autocomplete="one-time-code" />
          </div>
          <div class="resend-hint">
            ${escapeHtml(t('resendPrefix'))}<button type="button" class="inline-resend-link" id="resend-code-link" ${remainingSeconds > 0 ? 'disabled' : ''}>${escapeHtml(resendLabel)}</button>
          </div>
          <button type="submit" class="btn-submit" id="step4-verify-next-btn">${escapeHtml(t('nextStep'))}</button>
        </form>
      </div>
    `;
  }

  if (step === 5) {
    return `
      <div class="step-panel ${slideClass}">
        <h1>${escapeHtml(t('step4Title'))}</h1>
        <p>${escapeHtml(t('step4Subtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <form id="register-step5-password-form" novalidate>
          <div class="form-group">
            <h3>${escapeHtml(t('passwordLabel'))}</h3>
            <input type="password" id="reg-password" class="form-input" value="${escapeHtml(registerDraft.password)}" placeholder="${escapeHtml(t('registerPasswordPlaceholder'))}" autocomplete="new-password" />
          </div>
          <div class="form-group">
            <h3>${escapeHtml(t('confirmPasswordLabel'))}</h3>
            <input type="password" id="reg-password-confirm" class="form-input" value="${escapeHtml(registerDraft.confirmPassword)}" placeholder="${escapeHtml(t('confirmPasswordPlaceholder'))}" autocomplete="new-password" />
          </div>
          <div class="h20"></div>
          <button type="submit" class="btn-submit" id="register-submit-btn">${escapeHtml(t('registerSubmit'))}</button>
        </form>
      </div>
    `;
  }

  const firstName = currentUser?.firstName || registerDraft.firstName || formatUserDisplayName(currentUser);
  const welcomeTitle = t('welcomeTitle').replace('{name}', firstName);

  return `
    <div class="step-panel ${slideClass}">
      <h1>${escapeHtml(welcomeTitle)}</h1>
      <p>${escapeHtml(t('welcomeSubtitle'))}</p>

      <button type="button" class="btn-submit" id="enter-console-btn">${escapeHtml(t('enterConsole'))}</button>
    </div>
  `;
}

function renderRegisterCardInner(animateStep = true) {
  const showBack = registerDraft.step >= 1 && registerDraft.step <= 5;

  return `
    ${
      showBack
        ? `<div class="card-top-bar">
             <button type="button" class="step-back-btn" id="step-back-btn">
               <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="square" stroke-linejoin="miter" aria-hidden="true">
                 <path d="M15 18L9 12L15 6" />
               </svg>
               <span>${escapeHtml(t('stepBack'))}</span>
             </button>
           </div>`
        : ''
    }
    <div class="step-viewport">
      ${renderRegisterStepContent(animateStep)}
    </div>
  `;
}

function renderRegisterView() {
  return `
    ${renderHeader(false)}
    <main class="page-main">
      <div class="login-container page-enter" id="register-card-container">
        ${renderRegisterCardInner(false)}
      </div>
    </main>
  `;
}

function openConfirmModal({ title, message, cancelText = '', confirmText, variant = '', onConfirm }) {
  if (!modalRoot) {
    return;
  }

  showUnder18Modal = true;
  const dialogClass = variant ? `modal-dialog ${variant}` : 'modal-dialog';
  const cancelBtnHtml = cancelText
    ? `<button type="button" class="btn-outline" id="active-modal-cancel-btn">${escapeHtml(cancelText)}</button>`
    : '';
  modalRoot.innerHTML = `
    <div class="modal-overlay" id="active-modal-overlay">
      <div class="${dialogClass}" role="alertdialog" aria-modal="true" aria-labelledby="active-modal-title">
        <div class="modal-title" id="active-modal-title">${escapeHtml(title)}</div>
        <div class="modal-body">${escapeHtml(message)}</div>
        <div class="modal-actions">
          ${cancelBtnHtml}
          <button type="button" class="btn-submit" id="active-modal-confirm-btn">${escapeHtml(confirmText)}</button>
        </div>
      </div>
    </div>
  `;

  document.getElementById('active-modal-cancel-btn')?.addEventListener('click', () => {
    closeActiveModal();
  });

  document.getElementById('active-modal-confirm-btn')?.addEventListener('click', () => {
    closeActiveModal(onConfirm);
  });
}

function openAdminDeleteBlockedModal() {
  openConfirmModal({
    title: t('icDeleteTitle'),
    message: t('adminDeleteBlockedMessage'),
    confirmText: t('adminDeleteBlockedAcknowledgeBtn'),
    variant: 'accent'
  });
}

function openInputModal({ title, label, value = '', placeholder = '', cancelText, confirmText, onConfirm }) {
  if (!modalRoot) {
    return;
  }

  showUnder18Modal = true;
  modalRoot.innerHTML = `
    <div class="modal-overlay" id="active-modal-overlay">
      <div class="modal-dialog accent" role="dialog" aria-modal="true" aria-labelledby="active-modal-title">
        <div class="modal-title" id="active-modal-title">${escapeHtml(title)}</div>
        <form id="active-modal-input-form" novalidate>
          <div class="modal-input-group">
            <div class="form-group">
              <h3>${escapeHtml(label)}</h3>
              <input type="text" id="active-modal-input" class="form-input" maxlength="64" value="${escapeHtml(value)}" placeholder="${escapeHtml(placeholder)}" />
            </div>
          </div>
          <div class="modal-actions">
            <button type="button" class="btn-outline" id="active-modal-cancel-btn">${escapeHtml(cancelText)}</button>
            <button type="submit" class="btn-submit" id="active-modal-confirm-btn">${escapeHtml(confirmText)}</button>
          </div>
        </form>
      </div>
    </div>
  `;

  const inputEl = document.getElementById('active-modal-input');
  if (inputEl) {
    inputEl.focus();
    window.requestAnimationFrame(() => {
      inputEl.focus();
      if (value) {
        inputEl.select();
      }
    });
  }

  document.getElementById('active-modal-cancel-btn')?.addEventListener('click', () => {
    closeActiveModal();
  });

  document.getElementById('active-modal-input-form')?.addEventListener('submit', (event) => {
    event.preventDefault();
    const entered = inputEl ? inputEl.value.trim() : '';
    closeActiveModal(() => {
      onConfirm?.(entered);
    });
  });
}

function openUnder18Modal() {
  openConfirmModal({
    title: t('under18Title'),
    message: t('under18Message'),
    cancelText: t('under18Cancel'),
    confirmText: t('under18Confirm'),
    onConfirm: () => {
      registerDraft.under18Confirmed = true;
      goRegisterStep(3, 'next');
    }
  });
}

function openLogoutConfirmModal() {
  setAccountMenuState(false);
  setSidebarState(false);
  openConfirmModal({
    title: t('logoutConfirmTitle'),
    message: t('logoutConfirmMessage'),
    cancelText: t('logoutConfirmCancel'),
    confirmText: t('logoutConfirmOk'),
    variant: 'accent',
    onConfirm: () => {
      handleLogout();
    }
  });
}

function closeActiveModal(onClosed) {
  if (!modalRoot) {
    showUnder18Modal = false;
    onClosed?.();
    return;
  }

  const overlay = document.getElementById('active-modal-overlay');
  if (!overlay) {
    modalRoot.innerHTML = '';
    showUnder18Modal = false;
    onClosed?.();
    return;
  }

  if (overlay.classList.contains('closing')) {
    return;
  }

  const cancelBtn = document.getElementById('active-modal-cancel-btn');
  const confirmBtn = document.getElementById('active-modal-confirm-btn');
  if (cancelBtn) cancelBtn.disabled = true;
  if (confirmBtn) confirmBtn.disabled = true;

  overlay.classList.add('closing');

  let finished = false;
  const finish = () => {
    if (finished) {
      return;
    }
    finished = true;
    modalRoot.innerHTML = '';
    showUnder18Modal = false;
    onClosed?.();
  };

  overlay.addEventListener('animationend', (event) => {
    if (event.target === overlay) {
      finish();
    }
  });
  window.setTimeout(finish, 180);
}

function clearModalImmediate() {
  if (modalRoot) {
    modalRoot.innerHTML = '';
  }
  showUnder18Modal = false;
}

function renderPersonalInfoSubHeader(title, backPath) {
  return `
    <div class="pi-sub-header">
      <a href="${escapeHtml(backPath)}" class="pi-back-btn" data-link aria-label="${escapeHtml(t('backAria'))}">
        ${svgBackArrow(20)}
      </a>
      <h1 class="pi-sub-title">${escapeHtml(title)}</h1>
    </div>
  `;
}

function renderPersonalInfoMainView() {
  const fullName = formatUserDisplayName(currentUser) || '-';
  const genderText = formatGenderLabel(currentUser?.gender);
  const emailText = currentUser?.email || '-';
  const birthdayText = formatBirthdayDisplay(currentUser?.birthDate);
  const languageText = formatPreferredLanguageLabel(currentUser?.preferredLanguage || currentLang);

  const adminBannerHtml = currentUser?.isAdmin
    ? `
      <div class="pi-card">
        <div class="pi-row pi-row-static">
          <div class="pi-row-icon">${svgShieldIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('piAdminWelcome'))}</div>
          </div>
        </div>
      </div>
    `
    : '';

  return `
    <h1 class="pi-page-title">${escapeHtml(t('piTitle'))}</h1>
    ${adminBannerHtml}
    <div class="pi-card">
      <a href="/personal-info/name" class="pi-row" data-link>
        <div class="pi-row-icon">${svgIdCardIcon(20)}</div>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piNameLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(fullName)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <a href="/personal-info/gender" class="pi-row" data-link>
        <div class="pi-row-icon">${svgUserIcon(20)}</div>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piGenderLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(genderText)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <a href="/personal-info/email" class="pi-row" data-link>
        <div class="pi-row-icon">${svgMailIcon(20)}</div>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piEmailLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(emailText)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <a href="/personal-info/birthday" class="pi-row" data-link>
        <div class="pi-row-icon">${svgBirthdayCakeIcon(20)}</div>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piBirthdayLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(birthdayText)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <a href="/personal-info/language" class="pi-row" data-link>
        <div class="pi-row-icon">${svgGlobeIcon(20)}</div>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piLanguageLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(languageText)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>
    </div>
  `;
}

function renderPersonalInfoNameView() {
  const fullName = formatUserDisplayName(currentUser) || '-';
  const usernameText = currentUser?.username || t('piNoUsername');

  return `
    ${renderPersonalInfoSubHeader(t('piNameLabel'), '/personal-info')}
    <div class="pi-card">
      <a href="/personal-info/name/edit" class="pi-row" data-link>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piNameLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(fullName)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <a href="/personal-info/name/username" class="pi-row" data-link>
        <div class="pi-row-body">
          <div class="pi-row-label">${escapeHtml(t('piUsernameLabel'))}</div>
          <div class="pi-row-value">${escapeHtml(usernameText)}</div>
        </div>
        <div class="pi-row-chevron">${svgChevronRight(18)}</div>
      </a>

      <div class="pi-note-block">
        <div class="pi-note-title">${escapeHtml(t('piNameWhoTitle'))}</div>
        <div class="pi-note-row">
          <span class="pi-note-icon">${svgUsersGroupIcon(20)}</span>
          <p class="pi-note-text">${escapeHtml(t('piNameWhoDesc'))}</p>
        </div>
      </div>
    </div>
  `;
}

function renderPersonalInfoNameEditView() {
  return `
    ${renderPersonalInfoSubHeader(t('piNameLabel'), '/personal-info/name')}
    <div class="pi-card pi-card-padded">
      <div id="status-banner" class="status-banner"></div>
      <form id="pi-name-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('firstNameLabel'))}</h3>
          <input type="text" id="pi-first-name" class="form-input" maxlength="64" value="${escapeHtml(currentUser?.firstName || '')}" placeholder="${escapeHtml(t('firstNamePlaceholder'))}" autocomplete="given-name" />
        </div>
        <div class="form-group">
          <h3>${escapeHtml(t('middleNameLabel'))}</h3>
          <input type="text" id="pi-middle-name" class="form-input" maxlength="64" value="${escapeHtml(currentUser?.middleName || '')}" placeholder="${escapeHtml(t('middleNamePlaceholder'))}" autocomplete="additional-name" />
        </div>
        <div class="form-group">
          <h3>${escapeHtml(t('lastNameLabel'))}</h3>
          <input type="text" id="pi-last-name" class="form-input" maxlength="64" value="${escapeHtml(currentUser?.lastName || '')}" placeholder="${escapeHtml(t('lastNamePlaceholder'))}" autocomplete="family-name" />
        </div>
        <div class="pi-actions-right">
          <a href="/personal-info/name" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
          <button type="submit" class="pi-btn-save" id="pi-name-save-btn">${escapeHtml(t('piSaveBtn'))}</button>
        </div>
      </form>
    </div>
  `;
}

function renderPersonalInfoUsernameView() {
  return `
    ${renderPersonalInfoSubHeader(t('piUsernameLabel'), '/personal-info/name')}
    <p class="pi-lead">${escapeHtml(t('piUsernameIntro'))}</p>
    <div class="pi-card pi-card-padded">
      <div id="status-banner" class="status-banner"></div>
      <form id="pi-username-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('piUsernameLabel'))}</h3>
          <input type="text" id="pi-username" class="form-input" maxlength="64" value="${escapeHtml(currentUser?.username || '')}" placeholder="${escapeHtml(t('usernamePlaceholderOptional'))}" autocomplete="username" />
        </div>
        <div class="pi-actions-right">
          <a href="/personal-info/name" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
          <button type="submit" class="pi-btn-save" id="pi-username-save-btn">${escapeHtml(t('piSaveBtn'))}</button>
        </div>
      </form>
    </div>
  `;
}

function renderPersonalInfoGenderView() {
  const genderOptions = [
    { value: 'male', label: t('genderMale') },
    { value: 'female', label: t('genderFemale') },
    { value: 'other', label: t('genderOther') },
    { value: 'prefer_not_to_say', label: t('genderPreferNot') }
  ];
  const currentGender = currentUser?.gender || '';

  return `
    ${renderPersonalInfoSubHeader(t('piGenderLabel'), '/personal-info')}
    <p class="pi-lead">${escapeHtml(t('piGenderIntro'))}</p>
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card">
      ${genderOptions
        .map(
          (opt) => `
            <button type="button"
                    class="pi-radio-row ${currentGender === opt.value ? 'selected' : ''}"
                    data-pi-gender="${opt.value}"
                    role="radio"
                    aria-checked="${currentGender === opt.value ? 'true' : 'false'}">
              <span class="pi-radio-box"><span class="pi-radio-dot"></span></span>
              <span class="pi-radio-label">${escapeHtml(opt.label)}</span>
            </button>
          `
        )
        .join('')}
    </div>
    <p class="pi-card-footer-note">${escapeHtml(t('piGenderFooter'))}</p>
  `;
}

function renderPersonalInfoEmailView() {
  return `
    ${renderPersonalInfoSubHeader(t('piEmailLabel'), '/personal-info')}
    <div class="pi-card pi-card-padded">
      <div class="pi-note-title">${escapeHtml(t('piEmailCardTitle'))}</div>
      <p class="pi-lead pi-lead-compact">${escapeHtml(t('piEmailIntro'))}</p>
      <div class="pi-email-address">${escapeHtml(currentUser?.email || '-')}</div>
      <a href="/personal-info/email/edit" class="pi-inline-btn" data-link>${escapeHtml(t('piEmailChangeBtn'))}</a>
    </div>
  `;
}

function renderPersonalInfoEmailEditView() {
  const remainingSeconds = getRemainingEmailCooldownSeconds();
  const sendLabel = remainingSeconds > 0 ? `${t('piSendCodeBtn')} (${remainingSeconds}s)` : t('piSendCodeBtn');

  return `
    ${renderPersonalInfoSubHeader(t('piEmailEditTitle'), '/personal-info/email')}
    <p class="pi-lead">${escapeHtml(t('piEmailEditIntro'))}</p>
    <div class="pi-card pi-card-padded">
      <div id="status-banner" class="status-banner"></div>
      <form id="pi-email-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('piNewEmailLabel'))}</h3>
          <input type="email" id="pi-new-email" class="form-input" maxlength="64" value="${escapeHtml(piEmailDraft.newEmail)}" placeholder="${escapeHtml(t('emailPlaceholderRequired'))}" autocomplete="email" />
        </div>
        <div class="form-group">
          <h3>${escapeHtml(t('emailCodeLabel'))}</h3>
          <div class="input-row">
            <input type="text" id="pi-email-code" class="form-input" maxlength="6" inputmode="numeric" value="${escapeHtml(piEmailDraft.code)}" placeholder="${escapeHtml(t('emailCodePlaceholder'))}" autocomplete="one-time-code" />
            <button type="button" class="btn-mini pi-send-code-btn" id="pi-send-email-code-btn" ${remainingSeconds > 0 ? 'disabled' : ''}>${escapeHtml(sendLabel)}</button>
          </div>
        </div>
        <div class="pi-actions-right">
          <a href="/personal-info/email" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
          <button type="submit" class="pi-btn-save" id="pi-email-save-btn">${escapeHtml(t('piSaveBtn'))}</button>
        </div>
      </form>
    </div>
  `;
}

function renderPersonalInfoBirthdayView() {
  if (!piBirthdayDraft.initialized) {
    piBirthdayDraft.birthDate = currentUser?.birthDate || '';
    piBirthdayDraft.initialized = true;
  }

  return `
    ${renderPersonalInfoSubHeader(t('piBirthdayLabel'), '/personal-info')}
    <p class="pi-lead">${escapeHtml(t('piBirthdayIntro'))}</p>
    <div class="pi-card pi-card-padded">
      <div id="status-banner" class="status-banner"></div>
      <form id="pi-birthday-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('birthDateLabel'))}</h3>
          ${renderCustomDatePicker()}
        </div>
        <div class="pi-actions-right">
          <a href="/personal-info" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
          <button type="submit" class="pi-btn-save" id="pi-birthday-save-btn">${escapeHtml(t('piSaveBtn'))}</button>
        </div>
      </form>
    </div>
  `;
}

function renderPersonalInfoLanguageView() {
  const activeLang = currentUser?.preferredLanguage || currentLang;

  return `
    ${renderPersonalInfoSubHeader(t('piLanguageLabel'), '/personal-info')}
    <p class="pi-lead">${escapeHtml(t('piLanguageIntro'))}</p>
    <h2 class="pi-section-subtitle">${escapeHtml(t('piLanguageSectionTitle'))}</h2>
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card">
      ${SUPPORTED_LANGUAGES.map(
        (item) => `
          <button type="button"
                  class="pi-radio-row ${activeLang === item.code ? 'selected' : ''}"
                  data-pi-lang="${item.code}"
                  role="radio"
                  aria-checked="${activeLang === item.code ? 'true' : 'false'}">
            <span class="pi-radio-box"><span class="pi-radio-dot"></span></span>
            <span class="pi-radio-label">${escapeHtml(item.label)}</span>
          </button>
        `
      ).join('')}
    </div>
  `;
}

function renderPasswordInputWithToggle(inputId, placeholder, autocomplete) {
  return `
    <div class="password-input-wrap">
      <input type="password" id="${escapeHtml(inputId)}" class="form-input" placeholder="${escapeHtml(placeholder)}" autocomplete="${escapeHtml(autocomplete)}" />
      <button type="button"
              class="password-toggle-btn"
              data-toggle-password="${escapeHtml(inputId)}"
              aria-label="${escapeHtml(t('piTogglePasswordAria'))}">
        ${svgEyeIcon(false, 18)}
      </button>
    </div>
  `;
}

function renderPersonalInfoPasswordView() {
  return `
    ${renderPersonalInfoSubHeader(t('piPasswordTitle'), '/security')}
    <p class="pi-lead">${escapeHtml(t('piPasswordIntro'))}</p>
    <div class="pi-card pi-card-padded">
      <div id="status-banner" class="status-banner"></div>
      <form id="pi-password-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('piNewPasswordLabel'))}</h3>
          ${renderPasswordInputWithToggle('pi-new-password', t('registerPasswordPlaceholder'), 'new-password')}
        </div>
        <div class="pi-strength-note">
          <strong>${escapeHtml(t('piPasswordStrengthTitle'))}</strong>
          <span>${escapeHtml(t('piPasswordStrengthDesc'))}</span>
        </div>
        <div class="form-group">
          <h3>${escapeHtml(t('piConfirmNewPasswordLabel'))}</h3>
          ${renderPasswordInputWithToggle('pi-confirm-new-password', t('confirmPasswordPlaceholder'), 'new-password')}
        </div>
        <div class="pi-actions-right">
          <a href="/security" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
          <button type="submit" class="pi-btn-save" id="pi-password-save-btn">${escapeHtml(t('piPasswordSubmitBtn'))}</button>
        </div>
      </form>
    </div>
  `;
}

function renderInfoControlMainInner() {
  return `
    <h1 class="pi-page-title">${escapeHtml(t('icTitle'))}</h1>

    <section class="sec-section">
      <h2 class="sec-section-title">${escapeHtml(t('icTermsSectionTitle'))}</h2>
      <div class="pi-card">
        <a href="/policy" class="pi-row" data-link>
          <div class="pi-row-icon">${svgDocumentIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('icPolicyTitle'))}</div>
            <div class="pi-row-value">${escapeHtml(t('icPolicySubtitle'))}</div>
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>
      </div>
    </section>

    <section class="sec-section">
      <h2 class="sec-section-title">${escapeHtml(t('icManageDataSectionTitle'))}</h2>
      <div class="pi-card">
        <a href="/information-control/delete-account" class="pi-row" data-link>
          <div class="pi-row-icon ic-danger-row-title">${svgTrashIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label ic-danger-row-title">${escapeHtml(t('icDeleteTitle'))}</div>
            <div class="pi-row-value">${escapeHtml(t('icDeleteSubtitle'))}</div>
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>
      </div>
    </section>
  `;
}

function renderDeleteAccountInner() {
  return `
    ${renderPersonalInfoSubHeader(t('icDeleteTitle'), '/information-control')}
    <div class="pi-card pi-card-padded">
      <h2 class="sec-section-title">${escapeHtml(t('deleteConfirmTitle'))}</h2>
      <div class="ic-danger-note">${escapeHtml(t('deleteConfirmWarning'))}</div>
      <div id="status-banner" class="status-banner"></div>
      <div class="pi-actions-right">
        <a href="/information-control" class="pi-btn-cancel" data-link>${escapeHtml(t('piCancelBtn'))}</a>
        <button type="button" class="sec-btn-danger" id="ic-delete-confirm-btn">${escapeHtml(t('deleteConfirmBtn'))}</button>
      </div>
    </div>
  `;
}

function renderInfoControlView(path) {
  const inner = path === '/information-control/delete-account'
    ? renderDeleteAccountInner()
    : renderInfoControlMainInner();
  return `
    ${renderHeader(true)}
    ${renderSidebar()}
    <main class="page-main">
      <div class="pi-container page-enter">
        ${inner}
      </div>
    </main>
  `;
}

function renderPolicyDocumentHtml() {
  const lang = getEffectiveUiLanguage();
  const brand = getBrandName();
  if (typeof policyMarkdownCache[lang] === 'string') {
    return renderPolicyMarkdown(policyMarkdownCache[lang], brand);
  }
  return renderPolicyDocumentByLang(lang, brand);
}

async function loadPolicyDocument(lang) {
  const token = ++policyRequestToken;
  try {
    const res = await apiRequest(`/api/v1/public/policy?lang=${encodeURIComponent(lang)}`, { method: 'GET' });
    if (token !== policyRequestToken) {
      return;
    }
    if (res.ok && res.payload?.success && typeof res.payload.data?.markdown === 'string') {
      policyMarkdownCache[lang] = res.payload.data.markdown;
      const host = document.getElementById('policy-doc-body');
      if (host && lang === getEffectiveUiLanguage()) {
        host.innerHTML = renderPolicyMarkdown(policyMarkdownCache[lang], getBrandName());
      }
    }
  } catch {

  }
}

function renderPolicyView() {
  const isLoggedIn = Boolean(currentUser);
  const backTarget = isLoggedIn ? '/information-control' : '/login';
  return `
    ${renderHeader(false, { hideAccountMenu: true })}
    <main class="page-main">
      <div class="pi-container page-enter">
        ${renderPersonalInfoSubHeader(t('policyTitle'), backTarget)}
        <div class="pi-card pi-card-padded policy-doc-card" id="policy-doc-body">
          ${renderPolicyDocumentHtml()}
        </div>
      </div>
    </main>
  `;
}

function renderPersonalInfoView(path) {
  let contentHtml = '';
  switch (path) {
    case '/personal-info/name':
      contentHtml = renderPersonalInfoNameView();
      break;
    case '/personal-info/name/edit':
      contentHtml = renderPersonalInfoNameEditView();
      break;
    case '/personal-info/name/username':
      contentHtml = renderPersonalInfoUsernameView();
      break;
    case '/personal-info/gender':
      contentHtml = renderPersonalInfoGenderView();
      break;
    case '/personal-info/email':
      contentHtml = renderPersonalInfoEmailView();
      break;
    case '/personal-info/email/edit':
      contentHtml = renderPersonalInfoEmailEditView();
      break;
    case '/personal-info/birthday':
      contentHtml = renderPersonalInfoBirthdayView();
      break;
    case '/personal-info/language':
      contentHtml = renderPersonalInfoLanguageView();
      break;
    default:
      contentHtml = renderPersonalInfoMainView();
      break;
  }

  return `
    ${renderHeader(true)}
    ${renderSidebar()}
    <main class="page-main">
      <div class="pi-container page-enter">
        ${contentHtml}
      </div>
    </main>
  `;
}

function renderSecurityOverviewInner() {
  const overview = securityCache.overview;
  const recentEvents = overview?.recentEvents || [];
  const totalEventsCount = overview?.totalEventsCount ?? 0;
  const twoStepEnabled = Boolean(overview?.twoStepEnabled);
  const passkeysCount = overview?.passkeysCount ?? 0;
  const authEnabled = Boolean(overview?.authenticatorEnabled);
  const groupedDevices = overview?.groupedDevices || [];
  const totalSessionsCount = overview?.totalSessionsCount ?? 0;

  const twoStepBadgeHtml = overview
    ? (twoStepEnabled
        ? `<span class="sec-badge-pill enabled">${svgCheckCircleIcon(13)}<span>${escapeHtml(
            overview.twoStepEnabledAt
              ? t('secTwoStepEnabledAt').replace('{date}', formatShortDate(overview.twoStepEnabledAt))
              : t('secTwoStepOn')
          )}</span></span>`
        : `<span class="sec-badge-pill neutral">${escapeHtml(t('secTwoStepOff'))}</span>`)
    : `<div class="pi-row-value">${escapeHtml(t('secLoading'))}</div>`;

  let passkeysText = t('secLoading');
  if (overview) {
    if (passkeysCount === 0) {
      passkeysText = t('secPasskeysNone');
    } else if (passkeysCount === 1) {
      passkeysText = t('secPasskeysOne');
    } else {
      passkeysText = t('secPasskeysCount').replace('{count}', String(passkeysCount));
    }
  }

  let authText = t('secLoading');
  if (overview) {
    authText = authEnabled
      ? t('secAuthenticatorAddedAt').replace('{date}', formatShortDate(overview.authenticatorAddedAt))
      : t('secAuthenticatorNone');
  }

  return `
    <h1 class="pi-page-title">${escapeHtml(t('secTitle'))}</h1>
    <div id="status-banner" class="status-banner"></div>

    <section class="sec-section">
      <h2 class="sec-section-title">${escapeHtml(t('secRecentActivityTitle'))}</h2>
      <div class="pi-card">
        ${
          !overview
            ? `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`
            : recentEvents.length === 0
              ? `<div class="sec-empty-row">${escapeHtml(t('secNoActivity'))}</div>`
              : recentEvents
                  .map(
                    (ev) => `
                      <div class="pi-row pi-row-static">
                        <div class="pi-row-body">
                          <div class="pi-row-label">${escapeHtml(formatSecurityEventTitle(ev))}</div>
                          <div class="pi-row-value">${escapeHtml(formatShortDate(ev.createdAt))}</div>
                        </div>
                      </div>
                    `
                  )
                  .join('')
        }
        <a href="/security/activity" class="pi-row" data-link>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secViewActivityBtn'))}</div>
          </div>
          ${overview ? `<span class="sec-count-badge">${escapeHtml(totalEventsCount)}</span>` : ''}
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>
      </div>
    </section>

    <section class="sec-section">
      <h2 class="sec-section-title">${escapeHtml(t('secSignInOptionsTitle'))}</h2>
      <p class="sec-section-desc">${escapeHtml(t('secSignInOptionsDesc'))}</p>
      <div class="pi-card">
        <a href="/security/two-step-verification" class="pi-row" data-link>
          <div class="pi-row-icon">${svgShieldLockIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secTwoStepTitle'))}</div>
            ${twoStepBadgeHtml}
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>

        <a href="/security/passkeys" class="pi-row" data-link>
          <div class="pi-row-icon">${svgPasskeyIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secPasskeysTitle'))}</div>
            <div class="pi-row-value">${escapeHtml(passkeysText)}</div>
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>

        <a href="/security/password" class="pi-row" data-link>
          <div class="pi-row-icon">${svgPasswordDotsIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secPasswordTitle'))}</div>
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>

        <a href="/security/authenticator" class="pi-row" data-link>
          <div class="pi-row-icon">${svgQrIcon(20)}</div>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secAuthenticatorTitle'))}</div>
            <div class="pi-row-value">${escapeHtml(authText)}</div>
          </div>
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>
      </div>
    </section>

    <section class="sec-section">
      <h2 class="sec-section-title">${escapeHtml(t('secDevicesTitle'))}</h2>
      <p class="sec-section-desc">${escapeHtml(t('secDevicesDesc'))}</p>
      <div class="pi-card">
        ${
          !overview
            ? `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`
            : groupedDevices
                .map((group) => {
                  const titleText =
                    group.count === 1
                      ? t('secSessionOnDeviceOne').replace('{device}', group.deviceType)
                      : t('secSessionsOnDevice')
                          .replace('{device}', group.deviceType)
                          .replace('{count}', String(group.count));
                  const namesText = (group.deviceNames || []).join(
                    currentLang === 'zh-CN' || currentLang === 'zh-TW' || currentLang === 'ja-JP' ? '、' : ', '
                  );
                  return `
                    <div class="pi-row pi-row-static">
                      <div class="pi-row-icon">${svgDeviceTypeIcon(group.deviceType, 20)}</div>
                      <div class="pi-row-body">
                        <div class="pi-row-label">${escapeHtml(titleText)}</div>
                        <div class="pi-row-value">${escapeHtml(namesText || group.deviceType)}</div>
                      </div>
                    </div>
                  `;
                })
                .join('')
        }
        <a href="/security/devices" class="pi-row" data-link>
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(t('secManageAllDevices'))}</div>
          </div>
          ${overview ? `<span class="sec-count-badge">${escapeHtml(totalSessionsCount)}</span>` : ''}
          <div class="pi-row-chevron">${svgChevronRight(18)}</div>
        </a>
      </div>
    </section>
  `;
}

function renderSecurityActivityInner() {
  const events = securityCache.activity;

  return `
    ${renderPersonalInfoSubHeader(t('secRecentActivityTitle'), '/security')}
    <p class="pi-lead">${escapeHtml(t('secActivityRetentionLead'))}</p>
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card">
      ${
        events === null
          ? `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`
          : events.length === 0
            ? `<div class="sec-empty-row">${escapeHtml(t('secNoActivity'))}</div>`
            : events
                .map(
                  (ev) => `
                    <div class="pi-row pi-row-static">
                      <div class="pi-row-icon">${svgDeviceTypeIcon(ev.deviceType || 'Unknown', 20)}</div>
                      <div class="pi-row-body">
                        <div class="pi-row-label">${escapeHtml(formatSecurityEventTitle(ev))}</div>
                        <div class="pi-row-value">${escapeHtml(formatDateTimeDisplay(ev.createdAt))}</div>
                      </div>
                    </div>
                  `
                )
                .join('')
      }
    </div>
  `;
}

function renderSecurityTwoStepInner() {
  const overview = securityCache.overview;
  const enabled = Boolean(overview?.twoStepEnabled);
  const authEnabled = Boolean(overview?.authenticatorEnabled);
  const hasEmail = Boolean(currentUser?.email);

  let activeMethodText = t('secTwoStepMethodFallback');
  if (authEnabled) {
    activeMethodText = t('secTwoStepMethodTotp');
  } else if (hasEmail) {
    activeMethodText = t('secTwoStepMethodEmail');
  }

  return `
    ${renderPersonalInfoSubHeader(t('secTwoStepTitle'), '/security')}
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card pi-card-padded">
      <div class="pi-note-title">${escapeHtml(enabled ? t('secTwoStepProtectedTitle') : t('secTwoStepUnprotectedTitle'))}</div>
      <p class="pi-lead pi-lead-compact">${escapeHtml(t('secTwoStepDesc1'))}</p>
      <p class="pi-lead pi-lead-tight">${escapeHtml(t('secTwoStepDesc2'))}</p>
      ${
        enabled
          ? `<p class="sec-section-desc sec-desc-md">
               <strong>${escapeHtml(t('secTwoStepActiveMethod'))}</strong>${escapeHtml(activeMethodText)}
             </p>`
          : ''
      }
      ${
        !overview
          ? `<div class="pi-row-value">${escapeHtml(t('secLoading'))}</div>`
          : enabled
            ? `<button type="button" class="sec-btn-danger" id="sec-two-step-toggle-btn" data-next-enabled="false">${escapeHtml(t('secDisableTwoStepBtn'))}</button>`
            : `<button type="button" class="pi-btn-save" id="sec-two-step-toggle-btn" data-next-enabled="true">${escapeHtml(t('secEnableTwoStepBtn'))}</button>`
      }
    </div>
  `;
}

function renderSecurityPasskeysInner() {
  const passkeys = securityCache.passkeys;

  return `
    ${renderPersonalInfoSubHeader(t('secPasskeysTitle'), '/security')}
    <p class="pi-lead">${escapeHtml(t('secPasskeysIntro'))}</p>
    <div id="status-banner" class="status-banner"></div>
    <div class="sec-toolbar-row">
      <button type="button" class="pi-inline-btn" id="sec-create-passkey-btn">${escapeHtml(t('secCreatePasskeyBtn'))}</button>
    </div>
    <div class="pi-card">
      <div class="pi-card-header">
        <div class="pi-note-title">${escapeHtml(t('secPasskeysCardTitle'))}</div>
      </div>
      ${
        passkeys === null
          ? `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`
          : passkeys.length === 0
            ? `<div class="sec-empty-row">${escapeHtml(t('secPasskeysEmpty'))}</div>`
            : passkeys
                .map(
                  (pk) => `
                    <div class="pi-row pi-row-static">
                      <div class="pi-row-icon">${svgPasskeyIcon(20)}</div>
                      <div class="pi-row-body">
                        <div class="pi-row-label">${escapeHtml(pk.name)}</div>
                        <div class="sec-meta-line">${escapeHtml(formatDateTimeDisplay(pk.createdAt))}</div>
                      </div>
                      <div class="sec-row-actions">
                        <button type="button"
                                class="sec-icon-btn"
                                data-rename-passkey="${escapeHtml(pk.id)}"
                                data-current-name="${escapeHtml(pk.name)}"
                                aria-label="${escapeHtml(t('secRenameAria'))}"
                                title="${escapeHtml(t('secRenameAria'))}">
                          ${svgPencilIcon(15)}
                        </button>
                        <button type="button"
                                class="sec-icon-btn danger"
                                data-delete-passkey="${escapeHtml(pk.id)}"
                                data-current-name="${escapeHtml(pk.name)}"
                                aria-label="${escapeHtml(t('secDeleteAria'))}"
                                title="${escapeHtml(t('secDeleteAria'))}">
                          ${svgTrashIcon(15)}
                        </button>
                      </div>
                    </div>
                  `
                )
                .join('')
      }
    </div>
  `;
}

function renderSecurityAuthenticatorInner() {
  const overview = securityCache.overview;
  const setup = securityCache.totpSetup;
  const enabled = Boolean(overview?.authenticatorEnabled);

  let cardHtml = `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`;
  if (setup) {
    cardHtml = `
      <p class="pi-lead pi-lead-compact">${escapeHtml(t('secAuthenticatorScanPrompt'))}</p>
      <div class="sec-qr-wrap">
        <div class="sec-qr-box">${setup.qrSvg}</div>
        <div class="sec-manual-key-label">${escapeHtml(t('secAuthenticatorManualLabel'))}</div>
        <div class="sec-manual-key">${escapeHtml(setup.manualKey)}</div>
      </div>
      <form id="sec-totp-verify-form" class="pi-form-left" novalidate>
        <div class="form-group">
          <h3>${escapeHtml(t('secAuthenticatorCodeLabel'))}</h3>
          <input type="text" id="sec-totp-code" class="form-input" maxlength="6" inputmode="numeric" placeholder="${escapeHtml(t('secAuthenticatorCodePlaceholder'))}" autocomplete="one-time-code" />
        </div>
        <div class="pi-actions-right">
          <button type="button" class="pi-btn-cancel" id="sec-totp-cancel-setup-btn">${escapeHtml(t('piCancelBtn'))}</button>
          <button type="submit" class="pi-btn-save" id="sec-totp-verify-btn">${escapeHtml(t('secAuthenticatorVerifyBtn'))}</button>
        </div>
      </form>
    `;
  } else if (overview) {
    if (enabled) {
      cardHtml = `
        <div class="pi-note-title">${escapeHtml(t('secAuthenticatorEnabledTitle'))}</div>
        <p class="pi-lead pi-lead-md">${escapeHtml(
          t('secAuthenticatorAddedAt').replace('{date}', formatDateTimeDisplay(overview.authenticatorAddedAt))
        )}</p>
        <div class="pi-actions-left">
          <button type="button" class="pi-inline-btn" id="sec-totp-start-btn">${escapeHtml(t('secAuthenticatorReplaceBtn'))}</button>
          <button type="button" class="sec-btn-danger" id="sec-totp-remove-btn">${escapeHtml(t('secAuthenticatorRemoveBtn'))}</button>
        </div>
      `;
    } else {
      cardHtml = `
        <p class="pi-lead pi-lead-md">${escapeHtml(t('secAuthenticatorIntro'))}</p>
        <button type="button" class="pi-btn-save" id="sec-totp-start-btn">${escapeHtml(t('secAuthenticatorStartBtn'))}</button>
      `;
    }
  }

  return `
    ${renderPersonalInfoSubHeader(t('secAuthenticatorTitle'), '/security')}
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card pi-card-padded">
      ${cardHtml}
    </div>
  `;
}

function renderSecurityDevicesInner() {
  const devices = securityCache.devices;

  return `
    ${renderPersonalInfoSubHeader(t('secDevicesTitle'), '/security')}
    <p class="pi-lead">${escapeHtml(t('secDevicesIntro'))}</p>
    <div id="status-banner" class="status-banner"></div>
    <div class="pi-card">
      ${
        devices === null
          ? `<div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>`
          : devices.length === 0
            ? `<div class="sec-empty-row">${escapeHtml(t('secDevicesEmpty'))}</div>`
            : devices
                .map(
                  (dev) => `
                    <div class="pi-row pi-row-static">
                      <div class="pi-row-icon">${svgDeviceTypeIcon(dev.deviceType, 20)}</div>
                      <div class="pi-row-body">
                        <div class="pi-row-label">
                          <span>${escapeHtml(dev.deviceName)}</span>
                          ${dev.isCurrent ? `<span class="sec-inline-tag">${escapeHtml(t('secDeviceCurrentTag'))}</span>` : ''}
                        </div>
                        <div class="sec-meta-line">${escapeHtml(dev.deviceType)} · ${escapeHtml(
                    t('secDeviceLastActive').replace('{time}', formatDateTimeDisplay(dev.lastActiveAt))
                  )}</div>
                      </div>
                      <div class="sec-row-actions">
                        <button type="button"
                                class="sec-icon-btn"
                                data-rename-device="${escapeHtml(dev.id)}"
                                data-current-name="${escapeHtml(dev.deviceName)}"
                                aria-label="${escapeHtml(t('secRenameAria'))}"
                                title="${escapeHtml(t('secRenameAria'))}">
                          ${svgPencilIcon(15)}
                        </button>
                        <button type="button"
                                class="sec-icon-btn danger"
                                data-revoke-device="${escapeHtml(dev.id)}"
                                data-current-name="${escapeHtml(dev.deviceName)}"
                                aria-label="${escapeHtml(t('secSignOutDeviceAria'))}"
                                title="${escapeHtml(t('secSignOutDeviceAria'))}">
                          ${svgLogoutIcon(15)}
                        </button>
                      </div>
                    </div>
                  `
                )
                .join('')
      }
    </div>
  `;
}

function renderSecurityContentByPath(path) {
  switch (path) {
    case '/security/activity':
      return renderSecurityActivityInner();
    case '/security/two-step-verification':
      return renderSecurityTwoStepInner();
    case '/security/passkeys':
      return renderSecurityPasskeysInner();
    case '/security/password':
      return renderPersonalInfoPasswordView();
    case '/security/authenticator':
      return renderSecurityAuthenticatorInner();
    case '/security/devices':
      return renderSecurityDevicesInner();
    default:
      return renderSecurityOverviewInner();
  }
}

function renderSecurityView(path) {
  return `
    ${renderHeader(true)}
    ${renderSidebar()}
    <main class="page-main">
      <div class="pi-container page-enter" id="security-route-content">
        ${renderSecurityContentByPath(path)}
      </div>
    </main>
  `;
}

function setBanner(message, type = 'error') {
  const banner = document.getElementById('status-banner');
  if (!banner) {
    return;
  }
  banner.textContent = message;
  banner.className = `status-banner visible ${type}`;
}

function clearBanner() {
  const banner = document.getElementById('status-banner');
  if (!banner) {
    return;
  }
  banner.textContent = '';
  banner.className = 'status-banner';
}

function setSidebarState(open) {
  sidebarOpen = open;
  document.getElementById('sidebar-menu')?.classList.toggle('active', open);
  document.getElementById('sidebar-overlay')?.classList.toggle('active', open);
}

function toggleSidebar() {
  if (window.innerWidth < 560) {
    setSidebarState(!sidebarOpen);
  } else {
    sidebarExpanded = !sidebarExpanded;
    document.getElementById('sidebar-menu')?.classList.toggle('expanded', sidebarExpanded);
  }
}

window.addEventListener('resize', () => {
  const mode = getSidebarMode();
  if (mode === lastSidebarMode) return;
  lastSidebarMode = mode;
  if (mode === 'drawer') {
    setSidebarState(false);
  } else {
    setSidebarState(false);
    sidebarExpanded = mode === 'wide';
    document.getElementById('sidebar-menu')?.classList.toggle('expanded', sidebarExpanded);
  }
});

function setLangMenuState(open) {
  langMenuOpen = open;
  if (open) {
    accountMenuOpen = false;
    document.getElementById('account-switcher')?.classList.remove('active');
    document.getElementById('account-btn')?.setAttribute('aria-expanded', 'false');
  }
  document.getElementById('lang-switcher')?.classList.toggle('active', open);
  document.getElementById('lang-btn')?.setAttribute('aria-expanded', open ? 'true' : 'false');
}

function setAccountMenuState(open) {
  accountMenuOpen = open;
  if (open) {
    langMenuOpen = false;
    document.getElementById('lang-switcher')?.classList.remove('active');
    document.getElementById('lang-btn')?.setAttribute('aria-expanded', 'false');
  }
  document.getElementById('account-switcher')?.classList.toggle('active', open);
  document.getElementById('account-btn')?.setAttribute('aria-expanded', open ? 'true' : 'false');
}

function setGenderMenuState(open) {
  genderMenuOpen = open;
  if (open) {
    setDatePickerOpen(false);
  }
  document.getElementById('gender-select-wrap')?.classList.toggle('active', open);
}

function formatYmd(year, month, day) {
  return `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
}

function isPersonalInfoBirthdayRoute() {
  return window.location.pathname.toLowerCase() === '/personal-info/birthday';
}

function getActiveBirthDate() {
  return isPersonalInfoBirthdayRoute() ? piBirthdayDraft.birthDate : registerDraft.birthDate;
}

function setActiveBirthDate(ymd) {
  if (isPersonalInfoBirthdayRoute()) {
    piBirthdayDraft.birthDate = ymd;
    return;
  }
  if (registerDraft.birthDate !== ymd) {
    registerDraft.birthDate = ymd;
    registerDraft.under18Confirmed = false;
  }
}

function syncDatePickerViewFromDraft() {
  const activeBirthDate = getActiveBirthDate();
  if (activeBirthDate) {
    const parts = activeBirthDate.split('-').map(Number);
    if (parts.length === 3 && !parts.some(Number.isNaN)) {
      datePickerState.viewYear = parts[0];
      datePickerState.viewMonth = parts[1];
      return;
    }
  }
  const now = new Date();
  datePickerState.viewYear = now.getFullYear();
  datePickerState.viewMonth = now.getMonth() + 1;
}

function renderDatePickerDropdownContent() {
  const now = new Date();
  const todayYear = now.getFullYear();
  const todayMonth = now.getMonth() + 1;
  const todayDay = now.getDate();
  const todayStr = formatYmd(todayYear, todayMonth, todayDay);
  const { viewYear, viewMonth, mode } = datePickerState;
  const months = t('dpMonths');
  const weekdays = t('dpWeekdays');
  const yearLabel = `${viewYear}${t('dpYearSuffix')}`;
  const monthLabel = months[viewMonth - 1];

  const isPrevDisabled = mode !== 'days' || (viewYear <= 1900 && viewMonth <= 1);
  const isNextDisabled = mode !== 'days' || (viewYear > todayYear || (viewYear === todayYear && viewMonth >= todayMonth));

  let bodyHtml = '';
  if (mode === 'years') {
    const yearButtons = [];
    for (let y = todayYear; y >= 1900; y -= 1) {
      yearButtons.push(`
        <button type="button"
                class="dp-grid-item ${y === viewYear ? 'selected' : ''}"
                data-dp-year="${y}">
          ${y}
        </button>
      `);
    }
    bodyHtml = `<div class="dp-years-grid" id="dp-years-grid">${yearButtons.join('')}</div>`;
  } else if (mode === 'months') {
    bodyHtml = `
      <div class="dp-months-grid">
        ${months
          .map((label, idx) => {
            const m = idx + 1;
            const disabled = viewYear > todayYear || (viewYear === todayYear && m > todayMonth);
            return `
              <button type="button"
                      class="dp-grid-item ${m === viewMonth ? 'selected' : ''}"
                      data-dp-month="${m}"
                      ${disabled ? 'disabled' : ''}>
                ${escapeHtml(label)}
              </button>
            `;
          })
          .join('')}
      </div>
    `;
  } else {
    const firstWeekday = (new Date(viewYear, viewMonth - 1, 1).getDay() + 6) % 7;
    const daysInMonth = new Date(viewYear, viewMonth, 0).getDate();
    const prevMonthYear = viewMonth === 1 ? viewYear - 1 : viewYear;
    const prevMonth = viewMonth === 1 ? 12 : viewMonth - 1;
    const daysInPrevMonth = new Date(prevMonthYear, prevMonth, 0).getDate();
    const nextMonthYear = viewMonth === 12 ? viewYear + 1 : viewYear;
    const nextMonth = viewMonth === 12 ? 1 : viewMonth + 1;

    const activeBirthDate = getActiveBirthDate();
    const cells = [];
    for (let i = firstWeekday - 1; i >= 0; i -= 1) {
      const d = daysInPrevMonth - i;
      const ymd = formatYmd(prevMonthYear, prevMonth, d);
      const disabled = prevMonthYear < 1900 || ymd > todayStr;
      cells.push(`
        <button type="button"
                class="dp-cell outside ${activeBirthDate === ymd ? 'selected' : ''} ${ymd === todayStr ? 'today' : ''}"
                data-dp-date="${ymd}"
                ${disabled ? 'disabled' : ''}>
          ${d}
        </button>
      `);
    }

    for (let d = 1; d <= daysInMonth; d += 1) {
      const ymd = formatYmd(viewYear, viewMonth, d);
      const disabled = ymd < '1900-01-01' || ymd > todayStr;
      cells.push(`
        <button type="button"
                class="dp-cell ${activeBirthDate === ymd ? 'selected' : ''} ${ymd === todayStr ? 'today' : ''}"
                data-dp-date="${ymd}"
                ${disabled ? 'disabled' : ''}>
          ${d}
        </button>
      `);
    }

    let trailingDay = 1;
    while (cells.length < 42) {
      const ymd = formatYmd(nextMonthYear, nextMonth, trailingDay);
      const disabled = nextMonthYear > todayYear || ymd > todayStr;
      cells.push(`
        <button type="button"
                class="dp-cell outside ${activeBirthDate === ymd ? 'selected' : ''} ${ymd === todayStr ? 'today' : ''}"
                data-dp-date="${ymd}"
                ${disabled ? 'disabled' : ''}>
          ${trailingDay}
        </button>
      `);
      trailingDay += 1;
    }

    bodyHtml = `
      <div class="dp-weekdays">
        ${weekdays.map((w) => `<div class="dp-weekday">${escapeHtml(w)}</div>`).join('')}
      </div>
      <div class="dp-days-grid">${cells.join('')}</div>
    `;
  }

  return `
    <div class="dp-header">
      <button type="button" class="dp-nav-btn" id="dp-prev-btn" ${isPrevDisabled ? 'disabled' : ''} aria-label="Previous month">
        <svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="square" aria-hidden="true">
          <path d="M15 18L9 12L15 6" />
        </svg>
      </button>
      <div class="dp-title-group">
        <button type="button" class="dp-title-btn ${mode === 'years' ? 'active' : ''}" id="dp-year-btn">${escapeHtml(yearLabel)}</button>
        <button type="button" class="dp-title-btn ${mode === 'months' ? 'active' : ''}" id="dp-month-btn">${escapeHtml(monthLabel)}</button>
      </div>
      <button type="button" class="dp-nav-btn" id="dp-next-btn" ${isNextDisabled ? 'disabled' : ''} aria-label="Next month">
        <svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="square" aria-hidden="true">
          <path d="M9 18L15 12L9 6" />
        </svg>
      </button>
    </div>
    ${bodyHtml}
    <div class="dp-footer">
      <button type="button" class="dp-footer-btn" id="dp-clear-btn">${escapeHtml(t('dpClear'))}</button>
      <button type="button" class="dp-footer-btn" id="dp-today-btn">${escapeHtml(t('dpToday'))}</button>
    </div>
  `;
}

function renderCustomDatePicker() {
  const activeBirthDate = getActiveBirthDate();
  const hasDate = Boolean(activeBirthDate);
  const displayText = hasDate ? activeBirthDate : t('birthDatePlaceholder');

  return `
    <div class="date-picker-wrap ${datePickerState.open ? 'active' : ''}" id="date-picker-wrap">
      <div class="date-trigger ${hasDate ? '' : 'placeholder'}" id="date-picker-trigger" tabindex="0" role="button" aria-expanded="${datePickerState.open ? 'true' : 'false'}">
        <span id="date-picker-display">${escapeHtml(displayText)}</span>
        <svg class="date-trigger-icon" viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="square" aria-hidden="true">
          <rect x="3" y="5" width="18" height="16" />
          <line x1="3" y1="10" x2="21" y2="10" />
          <line x1="8" y1="3" x2="8" y2="6" />
          <line x1="16" y1="3" x2="16" y2="6" />
        </svg>
      </div>
      <div class="date-picker-dropdown" id="date-picker-dropdown">
        ${renderDatePickerDropdownContent()}
      </div>
    </div>
  `;
}

function setDatePickerOpen(open) {
  datePickerState.open = open;
  if (open) {
    genderMenuOpen = false;
    document.getElementById('gender-select-wrap')?.classList.remove('active');
    syncDatePickerViewFromDraft();
    datePickerState.mode = 'days';
  }
  const wrap = document.getElementById('date-picker-wrap');
  const trigger = document.getElementById('date-picker-trigger');
  wrap?.classList.toggle('active', open);
  trigger?.setAttribute('aria-expanded', open ? 'true' : 'false');
  if (open) {
    refreshDatePickerDropdown();
  }
}

function refreshDatePickerDropdown() {
  const dropdown = document.getElementById('date-picker-dropdown');
  const trigger = document.getElementById('date-picker-trigger');
  const display = document.getElementById('date-picker-display');
  if (display && trigger) {
    const activeBirthDate = getActiveBirthDate();
    const hasDate = Boolean(activeBirthDate);
    display.textContent = hasDate ? activeBirthDate : t('birthDatePlaceholder');
    trigger.classList.toggle('placeholder', !hasDate);
  }
  if (!dropdown) {
    return;
  }
  dropdown.innerHTML = renderDatePickerDropdownContent();
  bindDatePickerDropdownEvents();

  if (datePickerState.mode === 'years') {
    const yearsGrid = document.getElementById('dp-years-grid');
    const selectedYearBtn = yearsGrid?.querySelector('.dp-grid-item.selected');
    selectedYearBtn?.scrollIntoView({ block: 'center' });
  }
}

function bindDatePickerDropdownEvents() {
  document.getElementById('dp-prev-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    if (datePickerState.viewMonth === 1) {
      if (datePickerState.viewYear > 1900) {
        datePickerState.viewYear -= 1;
        datePickerState.viewMonth = 12;
      }
    } else {
      datePickerState.viewMonth -= 1;
    }
    refreshDatePickerDropdown();
  });

  document.getElementById('dp-next-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    const now = new Date();
    const maxY = now.getFullYear();
    const maxM = now.getMonth() + 1;
    if (datePickerState.viewYear > maxY || (datePickerState.viewYear === maxY && datePickerState.viewMonth >= maxM)) {
      return;
    }
    if (datePickerState.viewMonth === 12) {
      datePickerState.viewYear += 1;
      datePickerState.viewMonth = 1;
    } else {
      datePickerState.viewMonth += 1;
    }
    refreshDatePickerDropdown();
  });

  document.getElementById('dp-year-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    datePickerState.mode = datePickerState.mode === 'years' ? 'days' : 'years';
    refreshDatePickerDropdown();
  });

  document.getElementById('dp-month-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    datePickerState.mode = datePickerState.mode === 'months' ? 'days' : 'months';
    refreshDatePickerDropdown();
  });

  document.querySelectorAll('[data-dp-year]').forEach((btn) => {
    btn.addEventListener('click', (event) => {
      event.stopPropagation();
      const year = Number(btn.getAttribute('data-dp-year'));
      datePickerState.viewYear = year;
      const now = new Date();
      if (year === now.getFullYear() && datePickerState.viewMonth > now.getMonth() + 1) {
        datePickerState.viewMonth = now.getMonth() + 1;
      }
      datePickerState.mode = 'months';
      refreshDatePickerDropdown();
    });
  });

  document.querySelectorAll('[data-dp-month]').forEach((btn) => {
    btn.addEventListener('click', (event) => {
      event.stopPropagation();
      datePickerState.viewMonth = Number(btn.getAttribute('data-dp-month'));
      datePickerState.mode = 'days';
      refreshDatePickerDropdown();
    });
  });

  document.querySelectorAll('[data-dp-date]').forEach((btn) => {
    btn.addEventListener('click', (event) => {
      event.stopPropagation();
      const ymd = btn.getAttribute('data-dp-date') || '';
      setActiveBirthDate(ymd);
      setDatePickerOpen(false);
      refreshDatePickerDropdown();
    });
  });

  document.getElementById('dp-clear-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    setActiveBirthDate('');
    setDatePickerOpen(false);
    refreshDatePickerDropdown();
  });

  document.getElementById('dp-today-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    const todayStr = getTodayDateString();
    const now = new Date();
    datePickerState.viewYear = now.getFullYear();
    datePickerState.viewMonth = now.getMonth() + 1;
    setActiveBirthDate(todayStr);
    setDatePickerOpen(false);
    refreshDatePickerDropdown();
  });
}

function switchLanguage(nextLang) {
  const normalized = normalizeWebLanguage(nextLang);
  if (!normalized) {
    return;
  }

  if (window.location.pathname.toLowerCase() === '/policy') {
    policyViewLang = normalized;
    langMenuOpen = false;
    document.documentElement.lang = normalized;
    render();
    return;
  }

  captureCurrentRegisterInputs();
  currentLang = normalized;
  langMenuOpen = false;
  try {
    localStorage.setItem(LANG_STORAGE_KEY, normalized);
  } catch {

  }

  document.documentElement.lang = normalized;
  if (currentUser) {
    currentUser = { ...currentUser, preferredLanguage: normalized };
    apiRequest('/api/v1/auth/language', {
      method: 'PATCH',
      body: JSON.stringify({ language: normalized })
    }).catch(() => {});
  }
  render();
}

function getRemainingEmailCooldownSeconds() {
  const diffMs = emailCodeCooldownUntil - Date.now();
  return diffMs > 0 ? Math.ceil(diffMs / 1000) : 0;
}

function updateSendCodeButtonState() {
  const remaining = getRemainingEmailCooldownSeconds();
  for (const id of ['resend-code-link', 'login-2fa-resend-link', 'login-email-resend-link']) {
    const resendEl = document.getElementById(id);
    if (resendEl) {
      if (remaining > 0) {
        resendEl.disabled = true;
        resendEl.textContent = `${t('resendLinkText')} (${remaining}s)`;
      } else {
        resendEl.disabled = false;
        resendEl.textContent = t('resendLinkText');
      }
    }
  }

  const piSendBtn = document.getElementById('pi-send-email-code-btn');
  if (piSendBtn) {
    if (remaining > 0) {
      piSendBtn.disabled = true;
      piSendBtn.textContent = `${t('piSendCodeBtn')} (${remaining}s)`;
    } else {
      piSendBtn.disabled = false;
      piSendBtn.textContent = t('piSendCodeBtn');
    }
  }

  if (remaining <= 0 && emailCodeTimerId !== null) {
    window.clearInterval(emailCodeTimerId);
    emailCodeTimerId = null;
  }
}

function startEmailCooldown(seconds) {
  emailCodeCooldownUntil = Date.now() + seconds * 1000;
  if (emailCodeTimerId !== null) {
    window.clearInterval(emailCodeTimerId);
  }
  updateSendCodeButtonState();
  emailCodeTimerId = window.setInterval(updateSendCodeButtonState, 500);
}

function captureCurrentRegisterInputs() {
  const path = window.location.pathname.toLowerCase();
  if (path === '/personal-info/email/edit') {
    const newEmailEl = document.getElementById('pi-new-email');
    const codeEl = document.getElementById('pi-email-code');
    if (newEmailEl) piEmailDraft.newEmail = newEmailEl.value;
    if (codeEl) piEmailDraft.code = codeEl.value;
    return;
  }

  if (path !== '/register') {
    return;
  }

  if (registerDraft.step === 1) {
    const firstEl = document.getElementById('reg-first-name');
    const middleEl = document.getElementById('reg-middle-name');
    const lastEl = document.getElementById('reg-last-name');
    if (firstEl) registerDraft.firstName = firstEl.value;
    if (middleEl) registerDraft.middleName = middleEl.value;
    if (lastEl) registerDraft.lastName = lastEl.value;
  } else if (registerDraft.step === 2) {

  } else if (registerDraft.step === 3) {
    const emailEl = document.getElementById('reg-email');
    const userEl = document.getElementById('reg-username');
    if (emailEl) registerDraft.email = emailEl.value;
    if (userEl) registerDraft.username = userEl.value;
  } else if (registerDraft.step === 4) {
    const codeEl = document.getElementById('reg-email-code');
    if (codeEl) registerDraft.emailCode = codeEl.value;
  } else if (registerDraft.step === 5) {
    const pwEl = document.getElementById('reg-password');
    const confirmEl = document.getElementById('reg-password-confirm');
    if (pwEl) registerDraft.password = pwEl.value;
    if (confirmEl) registerDraft.confirmPassword = confirmEl.value;
  }
}

function goRegisterStep(targetStep, direction) {
  genderMenuOpen = false;
  datePickerState.open = false;
  registerDraft.step = targetStep;
  registerDraft.direction = direction;

  const cardContainer = document.getElementById('register-card-container');
  if (cardContainer) {
    cardContainer.innerHTML = renderRegisterCardInner(true);
    bindLinkEvents(cardContainer);
    bindRegisterEvents();
    return;
  }

  render();
}

function isValidEmailClient(email) {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email) && email.length <= 64;
}

function isValidUsernameClient(username) {
  return /^[a-zA-Z0-9]+$/.test(username) && username.length <= 64;
}

function isValidPasswordClient(password) {
  if (!password || password.length < 8 || password.length > 64) {
    return false;
  }

  let hasLower = false;
  let hasUpper = false;
  let hasDigit = false;
  for (const ch of password) {
    const code = ch.charCodeAt(0);
    if (code < 0x21 || code > 0x7e) {
      return false;
    }
    if (ch >= 'a' && ch <= 'z') {
      hasLower = true;
    } else if (ch >= 'A' && ch <= 'Z') {
      hasUpper = true;
    } else if (ch >= '0' && ch <= '9') {
      hasDigit = true;
    }
  }

  return hasLower && hasUpper && hasDigit;
}

async function handleLogout() {
  await apiRequest('/api/v1/auth/logout', { method: 'POST' });
  clearPendingOAuthContext();
  currentUser = null;
  authChecked = true;
  accountMenuOpen = false;
  loginChallenge = null;
  loginDraft = createInitialLoginDraft();
  accountStepUp = { purpose: null, token: null, twoFactor: null };
  securityCache = {
    userId: null,
    overview: null,
    activity: null,
    passkeys: null,
    devices: null,
    totpSetup: null
  };
  navigate('/login');
}

function bindLinkEvents(scope = document) {
  scope.querySelectorAll('[data-link]').forEach((el) => {
    el.addEventListener('click', (event) => {
      event.preventDefault();
      const target = el.getAttribute('href');
      if (target) {
        navigate(target);
      }
    });
  });
}

function bindDatePickerTriggerEvents() {
  const trigger = document.getElementById('date-picker-trigger');
  if (!trigger || trigger.dataset.dpBound === '1') {
    return;
  }
  trigger.dataset.dpBound = '1';

  trigger.addEventListener('click', (event) => {
    event.stopPropagation();
    setDatePickerOpen(!datePickerState.open);
  });

  trigger.addEventListener('keydown', (event) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      event.stopPropagation();
      setDatePickerOpen(!datePickerState.open);
    }
  });

  bindDatePickerDropdownEvents();
}

function bindRegisterEvents() {

  document.getElementById('step-back-btn')?.addEventListener('click', () => {
    captureCurrentRegisterInputs();
    if (registerDraft.step > 0 && registerDraft.step <= 5) {
      goRegisterStep(registerDraft.step - 1, 'prev');
    }
  });

  document.getElementById('register-consent-agree-btn')?.addEventListener('click', () => {
    registerDraft.policyAccepted = true;
    goRegisterStep(1, 'next');
  });

  document.getElementById('register-consent-decline-btn')?.addEventListener('click', () => {
    registerDraft = createInitialRegisterDraft();
    navigate('/login');
  });

  document.getElementById('register-step1-form')?.addEventListener('submit', (event) => {
    event.preventDefault();
    const firstName = document.getElementById('reg-first-name').value.trim();
    const middleName = document.getElementById('reg-middle-name').value.trim();
    const lastName = document.getElementById('reg-last-name').value.trim();

    if (!firstName) {
      setBanner(t('errMissingFirstName'));
      return;
    }

    if (firstName.length > 64 || middleName.length > 64 || lastName.length > 64) {
      setBanner(t('errNameTooLong'));
      return;
    }

    registerDraft.firstName = firstName;
    registerDraft.middleName = middleName;
    registerDraft.lastName = lastName;
    goRegisterStep(2, 'next');
  });

  bindDatePickerTriggerEvents();

  document.getElementById('gender-select-trigger')?.addEventListener('click', (event) => {
    event.stopPropagation();
    setGenderMenuState(!genderMenuOpen);
  });

  document.querySelectorAll('[data-gender]').forEach((optionEl) => {
    optionEl.addEventListener('click', (event) => {
      event.stopPropagation();
      const val = optionEl.getAttribute('data-gender') || '';
      registerDraft.gender = val;
      const trigger = document.getElementById('gender-select-trigger');
      if (trigger) {
        trigger.textContent = optionEl.textContent.trim();
        trigger.classList.remove('placeholder');
      }
      document.querySelectorAll('[data-gender]').forEach((el) => {
        el.classList.toggle('selected', el.getAttribute('data-gender') === val);
      });
      setGenderMenuState(false);
    });
  });

  document.getElementById('register-step2-form')?.addEventListener('submit', (event) => {
    event.preventDefault();
    const birthDate = (registerDraft.birthDate || '').trim();
    if (!birthDate) {
      setBanner(t('errMissingBirthDate'));
      return;
    }

    const age = calculateAge(birthDate);
    if (age === null || age < 0 || birthDate < '1900-01-01' || birthDate > getTodayDateString()) {
      setBanner(t('errInvalidBirthDate'));
      return;
    }

    if (!registerDraft.gender) {
      setBanner(t('errMissingGender'));
      return;
    }

    if (age < 18 && !registerDraft.under18Confirmed) {
      openUnder18Modal();
      return;
    }

    goRegisterStep(3, 'next');
  });

  document.getElementById('register-step3-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const email = document.getElementById('reg-email').value.trim();
    const username = document.getElementById('reg-username').value.trim();
    const nextBtn = document.getElementById('step3-next-btn');

    if (!email) {
      setBanner(t('errMissingEmail'));
      return;
    }

    if (!isValidEmailClient(email)) {
      setBanner(t('errInvalidEmail'));
      return;
    }

    if (username && !isValidUsernameClient(username)) {
      setBanner(t('errInvalidUsername'));
      return;
    }

    nextBtn.disabled = true;
    try {
      const query = new URLSearchParams({ email });
      if (username) {
        query.set('username', username);
      }

      const availRes = await apiRequest(`/api/v1/auth/check-availability?${query.toString()}`, { method: 'GET' });
      if (!availRes.ok || !availRes.payload?.success) {
        setBanner(resolveApiError(availRes.payload, 'errRegisterFailed'));
        return;
      }

      const normalizedEmail = email.toLowerCase();
      const sameEmailInCooldown =
        registerDraft.lastSentEmail === normalizedEmail &&
        getRemainingEmailCooldownSeconds() > 0;

      if (!sameEmailInCooldown) {
        const sendRes = await apiRequest('/api/v1/auth/send-register-code', {
          method: 'POST',
          body: JSON.stringify({
            email,
            language: currentLang
          })
        });

        if (!sendRes.ok || !sendRes.payload?.success) {
          if (sendRes.status === 429 && sendRes.payload?.data?.retryAfterSeconds) {
            startEmailCooldown(sendRes.payload.data.retryAfterSeconds);
            if (registerDraft.lastSentEmail === normalizedEmail) {
              registerDraft.email = email;
              registerDraft.username = username;
              goRegisterStep(4, 'next');
              return;
            }
          }
          setBanner(resolveApiError(sendRes.payload, 'errEmailSendFailed'));
          return;
        }

        if (registerDraft.lastSentEmail !== normalizedEmail) {
          registerDraft.emailCode = '';
        }
        registerDraft.lastSentEmail = normalizedEmail;
        startEmailCooldown(sendRes.payload?.data?.cooldownSeconds || 60);
      }

      registerDraft.email = email;
      registerDraft.username = username;
      goRegisterStep(4, 'next');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      nextBtn.disabled = false;
    }
  });

  document.getElementById('resend-code-link')?.addEventListener('click', async () => {
    const resendLink = document.getElementById('resend-code-link');
    const email = (registerDraft.email || '').trim();
    if (!email || !resendLink || resendLink.disabled) {
      return;
    }

    resendLink.disabled = true;
    try {
      const res = await apiRequest('/api/v1/auth/send-register-code', {
        method: 'POST',
        body: JSON.stringify({
          email,
          language: currentLang
        })
      });

      if (!res.ok || !res.payload?.success) {
        if (res.status === 429 && res.payload?.data?.retryAfterSeconds) {
          startEmailCooldown(res.payload.data.retryAfterSeconds);
        } else {
          resendLink.disabled = false;
        }
        setBanner(resolveApiError(res.payload, 'errEmailSendFailed'));
        return;
      }

      registerDraft.lastSentEmail = email.toLowerCase();
      startEmailCooldown(res.payload?.data?.cooldownSeconds || 60);
      clearBanner();
    } catch {
      resendLink.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('register-step4-verify-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const emailCode = document.getElementById('reg-email-code').value.trim();
    const nextBtn = document.getElementById('step4-verify-next-btn');

    if (!/^\d{6}$/.test(emailCode)) {
      setBanner(t('errMissingEmailCode'));
      return;
    }

    nextBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/auth/verify-register-code', {
        method: 'POST',
        body: JSON.stringify({
          email: registerDraft.email,
          username: registerDraft.username || null,
          code: emailCode
        })
      });
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'errRegisterFailed'));
        return;
      }

      registerDraft.emailCode = emailCode;
      goRegisterStep(5, 'next');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      nextBtn.disabled = false;
    }
  });

  document.getElementById('register-step5-password-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (!registerDraft.policyAccepted) {
      goRegisterStep(0, 'prev');
      return;
    }
    const password = document.getElementById('reg-password').value;
    const confirmPassword = document.getElementById('reg-password-confirm').value;
    const submitBtn = document.getElementById('register-submit-btn');

    if (!password) {
      setBanner(t('errMissingPassword'));
      return;
    }

    if (!isValidPasswordClient(password)) {
      setBanner(t('errPasswordRule'));
      return;
    }

    if (password !== confirmPassword) {
      setBanner(t('errPasswordMismatch'));
      return;
    }

    registerDraft.password = password;
    registerDraft.confirmPassword = confirmPassword;

    submitBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/auth/register', {
        method: 'POST',
        body: JSON.stringify({
          firstName: registerDraft.firstName,
          middleName: registerDraft.middleName || null,
          lastName: registerDraft.lastName || null,
          birthDate: registerDraft.birthDate,
          gender: registerDraft.gender,
          email: registerDraft.email,
          emailCode: registerDraft.emailCode,
          username: registerDraft.username || null,
          password,
          preferredLanguage: currentLang
        })
      });

      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'errRegisterFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      authChecked = true;

      goRegisterStep(7, 'next');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      submitBtn.disabled = false;
    }
  });

  document.getElementById('enter-console-btn')?.addEventListener('click', () => {
    registerDraft = createInitialRegisterDraft();
    const pendingOAuthUrl = consumePendingOAuthReturnUrl();
    navigate(pendingOAuthUrl || '/personal-info');
  });
}

function bindPasswordToggleEvents(scope = document) {
  scope.querySelectorAll('[data-toggle-password]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const targetId = btn.getAttribute('data-toggle-password');
      const input = targetId ? document.getElementById(targetId) : null;
      if (!input) {
        return;
      }
      const nextVisible = input.type === 'password';
      input.type = nextVisible ? 'text' : 'password';
      btn.innerHTML = svgEyeIcon(nextVisible, 18);
    });
  });
}

function bindPersonalInfoEvents() {
  bindPasswordToggleEvents(document);

  document.getElementById('pi-name-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const firstName = document.getElementById('pi-first-name').value.trim();
    const middleName = document.getElementById('pi-middle-name').value.trim();
    const lastName = document.getElementById('pi-last-name').value.trim();
    const saveBtn = document.getElementById('pi-name-save-btn');

    if (!firstName) {
      setBanner(t('errMissingFirstName'));
      return;
    }
    if (firstName.length > 64 || middleName.length > 64 || lastName.length > 64) {
      setBanner(t('errNameTooLong'));
      return;
    }

    saveBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/name', {
        method: 'PATCH',
        body: JSON.stringify({
          firstName,
          middleName: middleName || null,
          lastName: lastName || null
        })
      });
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      navigate('/personal-info/name');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      saveBtn.disabled = false;
    }
  });

  document.getElementById('pi-username-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const username = document.getElementById('pi-username').value.trim();
    const saveBtn = document.getElementById('pi-username-save-btn');

    if (username && !isValidUsernameClient(username)) {
      setBanner(t('errInvalidUsername'));
      return;
    }

    saveBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/username', {
        method: 'PATCH',
        body: JSON.stringify({
          username: username || null
        })
      });
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      navigate('/personal-info/name');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      saveBtn.disabled = false;
    }
  });

  document.querySelectorAll('[data-pi-gender]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const nextGender = btn.getAttribute('data-pi-gender') || '';
      if (!nextGender || nextGender === currentUser?.gender) {
        return;
      }

      const allButtons = Array.from(document.querySelectorAll('[data-pi-gender]'));
      allButtons.forEach((item) => {
        item.disabled = true;
      });
      try {
        const res = await apiRequest('/api/v1/account/gender', {
          method: 'PATCH',
          body: JSON.stringify({ gender: nextGender })
        });
        if (!res.ok || !res.payload?.success) {
          setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
          return;
        }

        currentUser = res.payload.data.user;
        allButtons.forEach((item) => {
          const isSelected = item.getAttribute('data-pi-gender') === currentUser.gender;
          item.classList.toggle('selected', isSelected);
          item.setAttribute('aria-checked', isSelected ? 'true' : 'false');
        });
        clearBanner();
      } catch {
        setBanner(t('errNetwork'));
      } finally {
        allButtons.forEach((item) => {
          item.disabled = false;
        });
      }
    });
  });

  document.getElementById('pi-send-email-code-btn')?.addEventListener('click', async () => {
    const newEmailEl = document.getElementById('pi-new-email');
    const sendBtn = document.getElementById('pi-send-email-code-btn');
    const newEmail = (newEmailEl?.value || '').trim();

    if (!newEmail) {
      setBanner(t('errMissingEmail'));
      return;
    }
    if (!isValidEmailClient(newEmail)) {
      setBanner(t('errInvalidEmail'));
      return;
    }
    if (sendBtn.disabled) {
      return;
    }

    piEmailDraft.newEmail = newEmail;
    sendBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/send-email-change-code', {
        method: 'POST',
        body: JSON.stringify({
          newEmail,
          language: currentLang
        })
      });
      if (!res.ok || !res.payload?.success) {
        if (res.status === 429 && res.payload?.data?.retryAfterSeconds) {
          startEmailCooldown(res.payload.data.retryAfterSeconds);
        } else {
          sendBtn.disabled = false;
        }
        setBanner(resolveApiError(res.payload, 'errEmailSendFailed'));
        return;
      }

      piEmailDraft.lastSentEmail = newEmail.toLowerCase();
      startEmailCooldown(res.payload?.data?.cooldownSeconds || 60);
      clearBanner();
    } catch {
      sendBtn.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('pi-email-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const newEmail = document.getElementById('pi-new-email').value.trim();
    const code = document.getElementById('pi-email-code').value.trim();
    const saveBtn = document.getElementById('pi-email-save-btn');

    piEmailDraft.newEmail = newEmail;
    piEmailDraft.code = code;

    if (!newEmail) {
      setBanner(t('errMissingEmail'));
      return;
    }
    if (!isValidEmailClient(newEmail)) {
      setBanner(t('errInvalidEmail'));
      return;
    }
    if (!/^\d{6}$/.test(code)) {
      setBanner(t('errMissingEmailCode'));
      return;
    }

    saveBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/email', {
        method: 'PATCH',
        body: JSON.stringify({ newEmail, code })
      });
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      piEmailDraft = { newEmail: '', lastSentEmail: '', code: '' };
      navigate('/personal-info/email');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      saveBtn.disabled = false;
    }
  });

  if (document.getElementById('pi-birthday-form')) {
    bindDatePickerTriggerEvents();
    document.getElementById('pi-birthday-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      const birthDate = (piBirthdayDraft.birthDate || '').trim();
      const saveBtn = document.getElementById('pi-birthday-save-btn');

      if (!birthDate) {
        setBanner(t('errMissingBirthDate'));
        return;
      }
      const age = calculateAge(birthDate);
      if (age === null || age < 0 || birthDate < '1900-01-01' || birthDate > getTodayDateString()) {
        setBanner(t('errInvalidBirthDate'));
        return;
      }

      saveBtn.disabled = true;
      try {
        const res = await apiRequest('/api/v1/account/birthday', {
          method: 'PATCH',
          body: JSON.stringify({ birthDate })
        });
        if (!res.ok || !res.payload?.success) {
          setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
          return;
        }

        currentUser = res.payload.data.user;
        piBirthdayDraft = { initialized: false, birthDate: '' };
        navigate('/personal-info');
      } catch {
        setBanner(t('errNetwork'));
      } finally {
        saveBtn.disabled = false;
      }
    });
  }

  document.querySelectorAll('[data-pi-lang]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const nextLang = btn.getAttribute('data-pi-lang');
      if (nextLang) {
        switchLanguage(nextLang);
      }
    });
  });

  document.getElementById('pi-password-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const newPasswordEl = document.getElementById('pi-new-password');
    const confirmPasswordEl = document.getElementById('pi-confirm-new-password');
    const saveBtn = document.getElementById('pi-password-save-btn');

    const newPassword = newPasswordEl.value;
    const confirmPassword = confirmPasswordEl.value;

    if (!newPassword) {
      setBanner(t('errMissingPassword'));
      return;
    }
    if (!isValidPasswordClient(newPassword)) {
      setBanner(t('errPasswordRule'));
      return;
    }
    if (newPassword !== confirmPassword) {
      setBanner(t('errPasswordMismatch'));
      return;
    }

    saveBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/password', {
        method: 'PATCH',
        body: JSON.stringify({
          newPassword,
          stepUpToken: accountStepUp.token
        })
      });
      if (res.status === 401) {
        redirectToReloginWithTimeout();
        return;
      }
      if (res.payload?.code === 'STEP_UP_REQUIRED') {
        accountStepUp = { purpose: null, token: null, twoFactor: null };
        pendingBanner = { message: resolveApiError(res.payload, 'piErrSaveFailed'), type: 'error' };
        render();
        return;
      }
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      accountStepUp = { purpose: null, token: null, twoFactor: null };
      navigate('/security');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      saveBtn.disabled = false;
    }
  });

  bindInfoControlEvents();
}

function bindInfoControlEvents() {
  document.getElementById('ic-delete-confirm-btn')?.addEventListener('click', async () => {
    const deleteBtn = document.getElementById('ic-delete-confirm-btn');
    if (!deleteBtn || deleteBtn.disabled) {
      return;
    }

    deleteBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/account/delete', {
        method: 'POST',
        body: JSON.stringify({ stepUpToken: accountStepUp.token })
      });
      if (res.status === 401) {
        redirectToReloginWithTimeout();
        return;
      }
      if (res.payload?.code === 'STEP_UP_REQUIRED') {
        accountStepUp = { purpose: null, token: null, twoFactor: null };
        pendingBanner = { message: resolveApiError(res.payload, 'errServerError'), type: 'error' };
        render();
        return;
      }
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'errServerError'));
        return;
      }

      clearPendingOAuthContext();
      currentUser = null;
      authChecked = true;
      loginChallenge = null;
      loginDraft = createInitialLoginDraft();
      accountStepUp = { purpose: null, token: null, twoFactor: null };
      securityCache = {
        userId: null,
        overview: null,
        activity: null,
        passkeys: null,
        devices: null,
        totpSetup: null
      };
      navigate('/login');
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      deleteBtn.disabled = false;
    }
  });
}

function updateSecurityContentDom(path) {
  const container = document.getElementById('security-route-content');
  if (!container) {
    return;
  }
  container.innerHTML = renderSecurityContentByPath(path);
  bindLinkEvents(container);
  bindPersonalInfoEvents();
  bindSecurityEvents();
}

function clearOAuthConsentTimer() {
  if (oauthConsentTimerId !== null) {
    window.clearTimeout(oauthConsentTimerId);
    oauthConsentTimerId = null;
  }
}

function redirectToReloginWithTimeout(returnUrl = null) {
  clearOAuthConsentTimer();
  clearPendingOAuthContext();
  currentUser = null;
  authChecked = true;
  loginChallenge = null;
  loginDraft = createInitialLoginDraft();
  accountStepUp = { purpose: null, token: null, twoFactor: null };
  securityCache = {
    userId: null,
    overview: null,
    activity: null,
    passkeys: null,
    devices: null,
    totpSetup: null
  };
  if (returnUrl) {
    savePendingOAuthReturnUrl(returnUrl);
  }
  pendingBanner = { message: t('errSessionTimedOutRelogin'), type: 'error' };
  navigate('/login');
}

async function handleSecurityApiResponse(res) {
  if (res.status === 401) {
    redirectToReloginWithTimeout();
    return false;
  }
  return true;
}

async function loadSecurityRouteData(path) {
  if (!currentUser) {
    return;
  }
  if (securityCache.userId !== currentUser.id) {
    securityCache = {
      userId: currentUser.id,
      overview: null,
      activity: null,
      passkeys: null,
      devices: null,
      totpSetup: null
    };
  }

  const token = ++securityRequestToken;
  try {
    if (path === '/security' || path === '/security/two-step-verification' || path === '/security/authenticator') {
      const res = await apiRequest('/api/v1/security/overview', { method: 'GET' });
      if (!(await handleSecurityApiResponse(res)) || token !== securityRequestToken || window.location.pathname.toLowerCase() !== path) {
        return;
      }
      if (res.ok && res.payload?.success) {
        securityCache.overview = res.payload.data;
        updateSecurityContentDom(path);
      }
    } else if (path === '/security/activity') {
      const res = await apiRequest('/api/v1/security/activity', { method: 'GET' });
      if (!(await handleSecurityApiResponse(res)) || token !== securityRequestToken || window.location.pathname.toLowerCase() !== path) {
        return;
      }
      if (res.ok && res.payload?.success) {
        securityCache.activity = res.payload.data.events || [];
        updateSecurityContentDom(path);
      }
    } else if (path === '/security/passkeys') {
      const res = await apiRequest('/api/v1/security/passkeys', { method: 'GET' });
      if (!(await handleSecurityApiResponse(res)) || token !== securityRequestToken || window.location.pathname.toLowerCase() !== path) {
        return;
      }
      if (res.ok && res.payload?.success) {
        securityCache.passkeys = res.payload.data.passkeys || [];
        updateSecurityContentDom(path);
      }
    } else if (path === '/security/devices') {
      const res = await apiRequest('/api/v1/security/devices', { method: 'GET' });
      if (!(await handleSecurityApiResponse(res)) || token !== securityRequestToken || window.location.pathname.toLowerCase() !== path) {
        return;
      }
      if (res.ok && res.payload?.success) {
        securityCache.devices = res.payload.data.devices || [];
        updateSecurityContentDom(path);
      }
    }
  } catch {
    if (token === securityRequestToken && window.location.pathname.toLowerCase() === path) {
      setBanner(t('errNetwork'));
    }
  }
}

function getValidNotificationsCache() {
  if (!notificationsCache || !currentUser || notificationsCache.userId !== (currentUser.id || '')) {
    return null;
  }
  return notificationsCache;
}

function renderNotificationsInner() {
  const cached = getValidNotificationsCache();
  if (!cached && notificationsLoading) {
    return `
      <div class="pi-card">
        <div class="sec-empty-row">${escapeHtml(t('secLoading'))}</div>
      </div>
    `;
  }

  if (!cached) {
    return `
      <div class="pi-card">
        <div class="sec-empty-row">${escapeHtml(t('notifLoadFailed'))}</div>
      </div>
    `;
  }

  const serverEnabled = cached.serverEnabled || {};
  const prefs = cached.preferences || {};
  const items = [
    {
      key: 'login',
      enabledOnServer: Boolean(serverEnabled.login),
      checked: Boolean(prefs.login),
      title: t('notifLoginTitle'),
      desc: t('notifLoginDesc')
    },
    {
      key: 'logout',
      enabledOnServer: Boolean(serverEnabled.logout),
      checked: Boolean(prefs.logout),
      title: t('notifLogoutTitle'),
      desc: t('notifLogoutDesc')
    },
    {
      key: 'oauthAuthorize',
      enabledOnServer: Boolean(serverEnabled.oauthAuthorize),
      checked: Boolean(prefs.oauthAuthorize),
      title: t('notifOAuthTitle'),
      desc: t('notifOAuthDesc')
    },
    {
      key: 'securityChange',
      enabledOnServer: Boolean(serverEnabled.securityChange),
      checked: Boolean(prefs.securityChange),
      title: t('notifSecurityTitle'),
      desc: t('notifSecurityDesc')
    }
  ].filter((item) => item.enabledOnServer);

  if (items.length === 0) {
    return `
      <div class="pi-card">
        <div class="sec-empty-row">${escapeHtml(t('notifEmptyState'))}</div>
      </div>
    `;
  }

  return `
    <div class="pi-card">
      ${items.map((item) => `
        <div class="pi-row pi-row-static">
          <div class="pi-row-body">
            <div class="pi-row-label">${escapeHtml(item.title)}</div>
            <div class="pi-row-value">${escapeHtml(item.desc)}</div>
          </div>
          <button
            type="button"
            class="notif-switch ${item.checked ? 'active' : ''}"
            role="switch"
            aria-checked="${item.checked ? 'true' : 'false'}"
            aria-label="${escapeHtml(item.title)}"
            data-notif-key="${escapeHtml(item.key)}"></button>
        </div>
      `).join('')}
    </div>
  `;
}

function updateNotificationsContentDom() {
  const container = document.getElementById('notif-content-area');
  if (!container) {
    return;
  }
  container.innerHTML = renderNotificationsInner();
  bindNotificationsEvents();
}

function renderNotificationsView() {
  return `
    ${renderHeader(true)}
    ${renderSidebar()}
    <main class="page-main">
      <div class="pi-container page-enter">
        <h1 class="pi-page-title">${escapeHtml(t('notifTitle'))}</h1>
        <p class="sec-section-desc">${escapeHtml(t('notifSubtitle'))}</p>
        <div id="status-banner" class="status-banner"></div>
        <div id="notif-content-area">${renderNotificationsInner()}</div>
      </div>
    </main>
  `;
}

async function loadNotificationsData() {
  const token = ++notificationsRequestToken;
  notificationsLoading = true;
  if (!getValidNotificationsCache()) {
    updateNotificationsContentDom();
  }
  try {
    const res = await apiRequest('/api/v1/account/notifications', { method: 'GET' });
    if (token !== notificationsRequestToken || window.location.pathname.toLowerCase() !== '/notifications') {
      return;
    }
    notificationsLoading = false;
    if (res.status === 401) {
      currentUser = null;
      notificationsCache = null;
      navigate('/login', true);
      return;
    }
    if (res.ok && res.payload?.success && res.payload.data) {
      notificationsCache = {
        userId: currentUser?.id || '',
        serverEnabled: res.payload.data.serverEnabled || {},
        preferences: res.payload.data.preferences || {}
      };
    } else {
      setBanner(res.payload?.message || t('notifLoadFailed'));
    }
    updateNotificationsContentDom();
  } catch {
    if (token !== notificationsRequestToken || window.location.pathname.toLowerCase() !== '/notifications') {
      return;
    }
    notificationsLoading = false;
    setBanner(t('errNetwork'));
    updateNotificationsContentDom();
  }
}

function bindNotificationsEvents() {
  document.querySelectorAll('.notif-switch[data-notif-key]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const cached = getValidNotificationsCache();
      if (!cached) {
        return;
      }
      const key = btn.getAttribute('data-notif-key');
      if (!key) {
        return;
      }
      const prevValue = Boolean(cached.preferences?.[key]);
      const nextValue = !prevValue;
      const nextPrefs = {
        login: Boolean(cached.preferences?.login),
        logout: Boolean(cached.preferences?.logout),
        oauthAuthorize: Boolean(cached.preferences?.oauthAuthorize),
        securityChange: Boolean(cached.preferences?.securityChange),
        [key]: nextValue
      };

      const allButtons = Array.from(document.querySelectorAll('.notif-switch[data-notif-key]'));
      allButtons.forEach((el) => {
        el.disabled = true;
      });
      btn.classList.toggle('active', nextValue);
      btn.setAttribute('aria-checked', nextValue ? 'true' : 'false');

      try {
        const res = await apiRequest('/api/v1/account/notifications', {
          method: 'PATCH',
          body: JSON.stringify(nextPrefs)
        });
        if (res.status === 401) {
          currentUser = null;
          notificationsCache = null;
          navigate('/login', true);
          return;
        }
        if (res.ok && res.payload?.success && res.payload.data) {
          const syncedPrefs = res.payload.data.preferences || nextPrefs;
          notificationsCache = {
            userId: currentUser?.id || '',
            serverEnabled: res.payload.data.serverEnabled || cached.serverEnabled || {},
            preferences: syncedPrefs
          };
          document.querySelectorAll('.notif-switch[data-notif-key]').forEach((el) => {
            const itemKey = el.getAttribute('data-notif-key');
            if (!itemKey) return;
            const enabled = Boolean(syncedPrefs[itemKey]);
            el.classList.toggle('active', enabled);
            el.setAttribute('aria-checked', enabled ? 'true' : 'false');
          });
          clearBanner();
          return;
        }
        btn.classList.toggle('active', prevValue);
        btn.setAttribute('aria-checked', prevValue ? 'true' : 'false');
        setBanner(res.payload?.message || t('errGeneric'));
      } catch {
        btn.classList.toggle('active', prevValue);
        btn.setAttribute('aria-checked', prevValue ? 'true' : 'false');
        setBanner(t('errNetwork'));
      } finally {
        document.querySelectorAll('.notif-switch[data-notif-key]').forEach((el) => {
          el.disabled = false;
        });
      }
    });
  });
}

function bindSecurityEvents() {

  document.getElementById('sec-two-step-toggle-btn')?.addEventListener('click', async () => {
    const btn = document.getElementById('sec-two-step-toggle-btn');
    if (!btn || btn.disabled) {
      return;
    }
    const nextEnabled = btn.getAttribute('data-next-enabled') === 'true';
    btn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/security/two-step', {
        method: 'PATCH',
        body: JSON.stringify({ enabled: nextEnabled })
      });
      if (!(await handleSecurityApiResponse(res))) {
        return;
      }
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        btn.disabled = false;
        return;
      }
      securityCache.overview = {
        ...(securityCache.overview || {}),
        twoStepEnabled: res.payload.data.twoStepEnabled,
        twoStepEnabledAt: res.payload.data.twoStepEnabledAt
      };
      updateSecurityContentDom('/security/two-step-verification');
      clearBanner();
    } catch {
      btn.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('sec-create-passkey-btn')?.addEventListener('click', () => {
    if (!isPasskeySupportedClient()) {
      setBanner(t('secPasskeyUnsupported'));
      return;
    }

    openInputModal({
      title: t('secPasskeyNameModalTitle'),
      label: t('secPasskeyNameLabel'),
      value: '',
      placeholder: t('secPasskeyNamePlaceholder'),
      cancelText: t('piCancelBtn'),
      confirmText: t('secPasskeyCreateConfirm'),
      onConfirm: async (customName) => {
        const createBtn = document.getElementById('sec-create-passkey-btn');
        if (createBtn) createBtn.disabled = true;
        try {
          const optRes = await apiRequest('/api/v1/security/passkeys/register/options', { method: 'POST' });
          if (!(await handleSecurityApiResponse(optRes))) {
            return;
          }
          if (!optRes.ok || !optRes.payload?.success) {
            setBanner(resolveApiError(optRes.payload, 'secPasskeyFailed'));
            return;
          }

          let credential;
          try {
            credential = await createPasskeyCredentialClient(optRes.payload.data);
          } catch {
            setBanner(t('secPasskeyFailed'));
            return;
          }

          const verifyRes = await apiRequest('/api/v1/security/passkeys/register/verify', {
            method: 'POST',
            body: JSON.stringify({
              name: customName || null,
              ...credential
            })
          });
          if (!(await handleSecurityApiResponse(verifyRes))) {
            return;
          }
          if (!verifyRes.ok || !verifyRes.payload?.success) {
            setBanner(resolveApiError(verifyRes.payload, 'secPasskeyFailed'));
            return;
          }

          securityCache.overview = null;
          await loadSecurityRouteData('/security/passkeys');
          clearBanner();
        } catch {
          setBanner(t('errNetwork'));
        } finally {
          if (createBtn) createBtn.disabled = false;
        }
      }
    });
  });

  document.querySelectorAll('[data-rename-passkey]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-rename-passkey');
      const currentName = btn.getAttribute('data-current-name') || '';
      if (!id) return;

      openInputModal({
        title: t('secPasskeyRenameTitle'),
        label: t('secPasskeyNameLabel'),
        value: currentName,
        placeholder: t('secPasskeyNamePlaceholder'),
        cancelText: t('piCancelBtn'),
        confirmText: t('piSaveBtn'),
        onConfirm: async (nextName) => {
          if (!nextName) {
            setBanner(t('secPasskeyNameLabel') + ': ' + (t('apiErrors')?.MISSING_PASSKEY_NAME || 'Required'));
            return;
          }
          try {
            const res = await apiRequest(`/api/v1/security/passkeys/${encodeURIComponent(id)}`, {
              method: 'PATCH',
              body: JSON.stringify({ name: nextName })
            });
            if (!(await handleSecurityApiResponse(res))) return;
            if (!res.ok || !res.payload?.success) {
              setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
              return;
            }
            await loadSecurityRouteData('/security/passkeys');
            clearBanner();
          } catch {
            setBanner(t('errNetwork'));
          }
        }
      });
    });
  });

  document.querySelectorAll('[data-delete-passkey]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-delete-passkey');
      const currentName = btn.getAttribute('data-current-name') || 'Passkey';
      if (!id) return;

      openConfirmModal({
        title: t('secPasskeyDeleteTitle'),
        message: t('secPasskeyDeleteMessage').replace('{name}', currentName),
        cancelText: t('piCancelBtn'),
        confirmText: t('secPasskeyDeleteConfirm'),
        variant: 'accent',
        onConfirm: async () => {
          try {
            const res = await apiRequest(`/api/v1/security/passkeys/${encodeURIComponent(id)}`, {
              method: 'DELETE'
            });
            if (!(await handleSecurityApiResponse(res))) return;
            if (!res.ok || !res.payload?.success) {
              setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
              return;
            }
            securityCache.overview = null;
            await loadSecurityRouteData('/security/passkeys');
            clearBanner();
          } catch {
            setBanner(t('errNetwork'));
          }
        }
      });
    });
  });

  document.getElementById('sec-totp-start-btn')?.addEventListener('click', async () => {
    const startBtn = document.getElementById('sec-totp-start-btn');
    if (startBtn) startBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/security/authenticator/setup', { method: 'POST' });
      if (!(await handleSecurityApiResponse(res))) return;
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        if (startBtn) startBtn.disabled = false;
        return;
      }
      securityCache.totpSetup = res.payload.data;
      updateSecurityContentDom('/security/authenticator');
    } catch {
      if (startBtn) startBtn.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('sec-totp-cancel-setup-btn')?.addEventListener('click', () => {
    securityCache.totpSetup = null;
    updateSecurityContentDom('/security/authenticator');
  });

  document.getElementById('sec-totp-verify-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    const code = document.getElementById('sec-totp-code')?.value.trim() || '';
    const verifyBtn = document.getElementById('sec-totp-verify-btn');
    if (!/^\d{6}$/.test(code)) {
      setBanner(t('errMissingEmailCode'));
      return;
    }

    if (verifyBtn) verifyBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/security/authenticator/verify', {
        method: 'POST',
        body: JSON.stringify({ code })
      });
      if (!(await handleSecurityApiResponse(res))) return;
      if (!res.ok || !res.payload?.success) {
        setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
        if (verifyBtn) verifyBtn.disabled = false;
        return;
      }

      securityCache.totpSetup = null;
      securityCache.overview = {
        ...(securityCache.overview || {}),
        authenticatorEnabled: true,
        authenticatorAddedAt: res.payload.data.authenticatorAddedAt
      };
      updateSecurityContentDom('/security/authenticator');
      clearBanner();
    } catch {
      if (verifyBtn) verifyBtn.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('sec-totp-remove-btn')?.addEventListener('click', () => {
    openConfirmModal({
      title: t('secAuthenticatorRemoveTitle'),
      message: t('secAuthenticatorRemoveMsg'),
      cancelText: t('piCancelBtn'),
      confirmText: t('secAuthenticatorRemoveConfirm'),
      variant: 'accent',
      onConfirm: async () => {
        try {
          const res = await apiRequest('/api/v1/security/authenticator', { method: 'DELETE' });
          if (!(await handleSecurityApiResponse(res))) return;
          if (!res.ok || !res.payload?.success) {
            setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
            return;
          }
          securityCache.overview = {
            ...(securityCache.overview || {}),
            authenticatorEnabled: false,
            authenticatorAddedAt: null
          };
          updateSecurityContentDom('/security/authenticator');
          clearBanner();
        } catch {
          setBanner(t('errNetwork'));
        }
      }
    });
  });

  document.querySelectorAll('[data-rename-device]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-rename-device');
      const currentName = btn.getAttribute('data-current-name') || '';
      if (!id) return;

      openInputModal({
        title: t('secDeviceRenameTitle'),
        label: t('secDeviceNameLabel'),
        value: currentName,
        placeholder: t('secDeviceNamePlaceholder'),
        cancelText: t('piCancelBtn'),
        confirmText: t('piSaveBtn'),
        onConfirm: async (nextName) => {
          if (!nextName) return;
          try {
            const res = await apiRequest(`/api/v1/security/devices/${encodeURIComponent(id)}`, {
              method: 'PATCH',
              body: JSON.stringify({ name: nextName })
            });
            if (!(await handleSecurityApiResponse(res))) return;
            if (!res.ok || !res.payload?.success) {
              setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
              return;
            }
            securityCache.overview = null;
            await loadSecurityRouteData('/security/devices');
            clearBanner();
          } catch {
            setBanner(t('errNetwork'));
          }
        }
      });
    });
  });

  document.querySelectorAll('[data-revoke-device]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const id = btn.getAttribute('data-revoke-device');
      const currentName = btn.getAttribute('data-current-name') || '';
      if (!id) return;

      openConfirmModal({
        title: t('secDeviceRevokeTitle'),
        message: t('secDeviceRevokeMsg').replace('{name}', currentName),
        cancelText: t('piCancelBtn'),
        confirmText: t('secDeviceRevokeConfirm'),
        variant: 'accent',
        onConfirm: async () => {
          try {
            const res = await apiRequest(`/api/v1/security/devices/${encodeURIComponent(id)}`, {
              method: 'DELETE'
            });
            if (!(await handleSecurityApiResponse(res))) return;
            if (!res.ok || !res.payload?.success) {
              setBanner(resolveApiError(res.payload, 'piErrSaveFailed'));
              return;
            }
            if (res.payload?.data?.signedOutCurrent) {
              currentUser = null;
              authChecked = true;
              loginChallenge = null;
              securityCache = {
                userId: null,
                overview: null,
                activity: null,
                passkeys: null,
                devices: null,
                totpSetup: null
              };
              navigate('/login');
              return;
            }
            securityCache.overview = null;
            await loadSecurityRouteData('/security/devices');
            clearBanner();
          } catch {
            setBanner(t('errNetwork'));
          }
        }
      });
    });
  });
}

function parseOAuthParamsFromLocation() {
  const params = new URLSearchParams(window.location.search);
  return {
    clientId: (params.get('client_id') || '').trim(),
    redirectUri: (params.get('redirect_uri') || '').trim(),
    responseType: (params.get('response_type') || 'code').trim(),
    state: params.get('state') || '',
    scope: params.get('scope') || 'openid profile email',
    nonce: params.get('nonce') || '',
    codeChallenge: params.get('code_challenge') || '',
    codeChallengeMethod: params.get('code_challenge_method') || '',
    prompt: params.get('prompt') || '',
    maxAge: params.get('max_age') ?? '',
    loginHint: params.get('login_hint') || '',
    idTokenHint: params.get('id_token_hint') || '',
    acrValues: params.get('acr_values') || ''
  };
}

function showOAuthTimeoutState(message = t('errSessionTimedOutRelogin')) {
  clearOAuthConsentTimer();
  oauthAuthorizeState = {
    queryKey: window.location.search,
    loading: false,
    clientInfo: null,
    errorType: 'timeout',
    errorTitle: t('errSessionTimedOutTitle'),
    errorMessage: message,
    errorRedirectUrl: null,
    loadedAt: 0
  };
  if (isOAuthAuthorizePath(window.location.pathname.toLowerCase())) {
    appRoot.innerHTML = renderOAuthAuthorizeView();
    bindEvents();
  }
}

function showOAuthErrorState(message, title = t('oauthErrorTitle'), errorRedirectUrl = null) {
  clearOAuthConsentTimer();
  oauthAuthorizeState = {
    queryKey: window.location.search,
    loading: false,
    clientInfo: null,
    errorType: 'error',
    errorTitle: title,
    errorMessage: message || t('errServerError'),
    errorRedirectUrl: errorRedirectUrl || null,
    loadedAt: 0
  };
  if (isOAuthAuthorizePath(window.location.pathname.toLowerCase())) {
    appRoot.innerHTML = renderOAuthAuthorizeView();
    bindEvents();
  }
}

function renderOAuthAuthorizeView() {
  const { clientId, redirectUri } = parseOAuthParamsFromLocation();
  const queryKey = window.location.search;
  const isCurrentLoaded = oauthAuthorizeState.queryKey === queryKey && !oauthAuthorizeState.loading;

  if (!clientId || !redirectUri) {
    return `
      ${renderHeader(false, { hideAccountMenu: true })}
      <main class="page-main">
        <div class="login-container page-enter">
          <h1>${escapeHtml(t('oauthErrorTitle'))}</h1>
          <p>${escapeHtml(t('oauthMissingParams'))}</p>
          <a href="/personal-info" class="btn-outline" data-link>${escapeHtml(t('oauthBackAccountBtn'))}</a>
        </div>
      </main>
    `;
  }

  if (!isCurrentLoaded) {
    return `
      ${renderHeader(false, { hideAccountMenu: true })}
      <main class="page-main">
        <div class="login-container page-enter">
          <h1>${escapeHtml(getBrandAccountTitle())}</h1>
          <p>${escapeHtml(t('secLoading'))}</p>
        </div>
      </main>
    `;
  }

  if (oauthAuthorizeState.errorType === 'timeout') {
    return `
      ${renderHeader(false, { hideAccountMenu: true })}
      <main class="page-main">
        <div class="login-container page-enter">
          <h1>${escapeHtml(oauthAuthorizeState.errorTitle || t('errSessionTimedOutTitle'))}</h1>
          <p>${escapeHtml(oauthAuthorizeState.errorMessage || t('errSessionTimedOutRelogin'))}</p>
          <button type="button" class="btn-submit" id="oauth-relogin-btn">${escapeHtml(t('oauthReloginBtn'))}</button>
        </div>
      </main>
    `;
  }

  if (oauthAuthorizeState.errorMessage || !oauthAuthorizeState.clientInfo) {
    return `
      ${renderHeader(false, { hideAccountMenu: true })}
      <main class="page-main">
        <div class="login-container page-enter">
          <h1>${escapeHtml(oauthAuthorizeState.errorTitle || t('oauthErrorTitle'))}</h1>
          <p>${escapeHtml(oauthAuthorizeState.errorMessage || t('errServerError'))}</p>
          ${
            oauthAuthorizeState.errorRedirectUrl
              ? `<a href="${escapeHtml(oauthAuthorizeState.errorRedirectUrl)}" class="btn-submit">${escapeHtml(t('oauthBackAppBtn'))}</a>`
              : `<button type="button" class="btn-submit" id="oauth-retry-btn">${escapeHtml(t('oauthRetryBtn'))}</button>`
          }
          <div class="h20"></div>
          <a href="/personal-info" class="btn-outline" data-link>${escapeHtml(t('oauthBackAccountBtn'))}</a>
        </div>
      </main>
    `;
  }

  const appName = oauthAuthorizeState.clientInfo.displayName;
  const iconUrl = oauthAuthorizeState.clientInfo.iconUrl;
  const accountPrimary = currentUser?.username || formatUserDisplayName(currentUser) || '-';
  const accountEmail = currentUser?.email || '';

  return `
    ${renderHeader(false, { hideAccountMenu: true })}
    <main class="page-main">
      <div class="login-container page-enter">
        ${renderOAuthAppIcon(iconUrl, appName)}
        <h1>${escapeHtml(t('oauthConfirmTitle').replace('{app}', appName))}</h1>
        <p class="oauth-confirm-subtitle">${escapeHtml(t('oauthConfirmSubtitle').replace('{app}', appName))}</p>

        <div class="oauth-account-chip">
          <div class="oauth-account-name">${escapeHtml(accountPrimary)}</div>
          ${accountEmail ? `<div class="oauth-account-email">${escapeHtml(accountEmail)}</div>` : ''}
        </div>

        <div id="status-banner" class="status-banner"></div>

        <div class="oauth-actions-row">
          <button type="button" class="btn-outline" id="oauth-deny-btn">${escapeHtml(t('oauthDenyBtn'))}</button>
          <button type="button" class="btn-submit" id="oauth-approve-btn">${escapeHtml(t('oauthApproveBtn'))}</button>
        </div>
      </div>
    </main>
  `;
}

async function loadOAuthAuthorizeClientInfo() {
  clearOAuthConsentTimer();
  const {
    clientId,
    redirectUri,
    responseType,
    state,
    scope,
    nonce,
    prompt,
    maxAge,
    loginHint,
    idTokenHint,
    acrValues
  } = parseOAuthParamsFromLocation();
  const queryKey = window.location.search;
  if (!clientId || !redirectUri) {
    showOAuthErrorState(t('oauthMissingParams'));
    return;
  }

  const token = ++oauthRequestToken;
  oauthAuthorizeState = {
    queryKey,
    loading: true,
    clientInfo: null,
    errorType: null,
    errorTitle: null,
    errorMessage: null,
    errorRedirectUrl: null,
    loadedAt: 0
  };

  const pendingCtx = getPendingOAuthContext();
  const reauthTicket =
    pendingCtx && pendingCtx.queryKey === queryKey && pendingCtx.reauthTicket ? pendingCtx.reauthTicket : '';

  const qs = new URLSearchParams();
  qs.set('client_id', clientId);
  qs.set('redirect_uri', redirectUri);
  if (responseType) qs.set('response_type', responseType);
  if (state) qs.set('state', state);
  if (scope) qs.set('scope', scope);
  if (nonce) qs.set('nonce', nonce);
  if (prompt) qs.set('prompt', prompt);
  if (maxAge !== '') qs.set('max_age', maxAge);
  if (loginHint) qs.set('login_hint', loginHint);
  if (idTokenHint) qs.set('id_token_hint', idTokenHint);
  if (acrValues) qs.set('acr_values', acrValues);
  if (reauthTicket) qs.set('reauth_ticket', reauthTicket);

  try {
    const res = await apiRequest(`/api/v1/oauth/client-info?${qs.toString()}`, { method: 'GET' });
    if (token !== oauthRequestToken || !isOAuthAuthorizePath(window.location.pathname.toLowerCase())) {
      return;
    }
    if (res.status === 401) {
      showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
      return;
    }
    if (!res.ok || !res.payload?.success) {
      clearPendingOAuthContext();
      showOAuthErrorState(
        resolveApiError(res.payload, 'errServerError'),
        t('oauthErrorTitle'),
        res.payload?.data?.redirectUrl || null
      );
      return;
    }

    const data = res.payload.data;
    if (data?.iconUrl) {
      const preloader = new Image();
      preloader.src = data.iconUrl;
    }
    if (data.action === 'redirect' && data.redirectUrl) {
      clearPendingOAuthContext();
      window.location.replace(data.redirectUrl);
      return;
    }

    if (data.requiresLogin) {
      const parsedParams = parseOAuthParamsFromLocation();
      savePendingOAuthContext({
        returnUrl: window.location.pathname + window.location.search,
        queryKey,
        clientId: data.clientId,
        redirectUri: data.redirectUri,
        state,
        authorizeParams: parsedParams,
        reauthTicket: data.reauthTicket || null,
        requiresLogin: true,
        reauthReason: data.reauthReason || 'unauthenticated',
        reauthMode: Boolean(data.reauthMode),
        requestedAcr: data.requestedAcr || null,
        strictUserLock: Boolean(data.strictUserLock),
        clientInfo: {
          displayName: data.displayName,
          iconUrl: data.iconUrl || null,
          redirectUri: data.redirectUri
        },
        hint: data.hint || null
      });
      oauthAuthorizeState = {
        queryKey: null,
        loading: false,
        clientInfo: null,
        errorType: null,
        errorTitle: null,
        errorMessage: null,
        errorRedirectUrl: null,
        loadedAt: 0
      };
      navigate('/login');
      return;
    }

    oauthAuthorizeState = {
      queryKey,
      loading: false,
      clientInfo: data,
      errorType: null,
      errorTitle: null,
      errorMessage: null,
      errorRedirectUrl: null,
      loadedAt: Date.now()
    };
    oauthConsentTimerId = window.setTimeout(() => {
      if (isOAuthAuthorizePath(window.location.pathname.toLowerCase())) {
        showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
      }
    }, OAUTH_CONSENT_TIMEOUT_MS);
  } catch {
    if (token !== oauthRequestToken) return;
    showOAuthErrorState(t('errNetwork'));
    return;
  }

  if (isOAuthAuthorizePath(window.location.pathname.toLowerCase())) {
    appRoot.innerHTML = renderOAuthAuthorizeView();
    bindEvents();
  }
}

function isOAuthConsentTimedOut() {
  return (
    !oauthAuthorizeState.loadedAt ||
    Date.now() - oauthAuthorizeState.loadedAt > OAUTH_CONSENT_TIMEOUT_MS
  );
}

async function submitOAuthApproveRequest(oauthParams, reauthTicket = null) {
  return apiRequest('/api/v1/oauth/approve', {
    method: 'POST',
    body: JSON.stringify({
      clientId: oauthParams.clientId,
      redirectUri: oauthParams.redirectUri,
      state: oauthParams.state,
      scope: oauthParams.scope,
      nonce: oauthParams.nonce || null,
      codeChallenge: oauthParams.codeChallenge || null,
      codeChallengeMethod: oauthParams.codeChallengeMethod || null,
      prompt: oauthParams.prompt || null,
      maxAge: oauthParams.maxAge !== '' && oauthParams.maxAge !== null && oauthParams.maxAge !== undefined
        ? String(oauthParams.maxAge)
        : null,
      loginHint: oauthParams.loginHint || null,
      idTokenHint: oauthParams.idTokenHint || null,
      acrValues: oauthParams.acrValues || null,
      reauthTicket
    })
  });
}

function bindOAuthAuthorizeEvents() {
  document.getElementById('oauth-relogin-btn')?.addEventListener('click', async () => {
    const returnUrl = window.location.pathname + window.location.search;
    await apiRequest('/api/v1/auth/logout', { method: 'POST' }).catch(() => {});
    oauthAuthorizeState = {
      queryKey: null,
      loading: false,
      clientInfo: null,
      errorType: null,
      errorTitle: null,
      errorMessage: null,
      loadedAt: 0
    };
    redirectToReloginWithTimeout(returnUrl);
  });

  document.getElementById('oauth-retry-btn')?.addEventListener('click', () => {
    oauthAuthorizeState = {
      queryKey: null,
      loading: false,
      clientInfo: null,
      errorType: null,
      errorTitle: null,
      errorMessage: null,
      loadedAt: 0
    };
    render();
  });

  document.getElementById('oauth-deny-btn')?.addEventListener('click', async () => {
    if (isOAuthConsentTimedOut()) {
      showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
      return;
    }

    const denyBtn = document.getElementById('oauth-deny-btn');
    const approveBtn = document.getElementById('oauth-approve-btn');
    const { clientId, redirectUri, state } = parseOAuthParamsFromLocation();
    if (denyBtn) denyBtn.disabled = true;
    if (approveBtn) approveBtn.disabled = true;

    try {
      const pendingCtx = getPendingOAuthContext();
      const res = await apiRequest('/api/v1/oauth/deny', {
        method: 'POST',
        body: JSON.stringify({
          clientId,
          redirectUri,
          state,
          reauthTicket: pendingCtx?.reauthTicket || null
        })
      });
      if (res.status === 401) {
        showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
        return;
      }
      if (!res.ok || !res.payload?.success || !res.payload?.data?.redirectUrl) {
        showOAuthErrorState(resolveApiError(res.payload, 'errServerError'));
        return;
      }
      clearOAuthConsentTimer();
      clearPendingOAuthContext();
      window.location.href = res.payload.data.redirectUrl;
    } catch {
      showOAuthErrorState(t('errNetwork'));
    }
  });

  document.getElementById('oauth-approve-btn')?.addEventListener('click', async () => {
    if (isOAuthConsentTimedOut()) {
      showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
      return;
    }

    const denyBtn = document.getElementById('oauth-deny-btn');
    const approveBtn = document.getElementById('oauth-approve-btn');
    const oauthParams = parseOAuthParamsFromLocation();
    if (denyBtn) denyBtn.disabled = true;
    if (approveBtn) approveBtn.disabled = true;

    const pendingCtx = getPendingOAuthContext();
    const reauthTicket =
      pendingCtx && pendingCtx.queryKey === window.location.search ? pendingCtx.reauthTicket || null : null;

    try {
      const res = await submitOAuthApproveRequest(oauthParams, reauthTicket);
      if (res.status === 401 || res.payload?.code === 'REAUTH_REQUIRED' || res.payload?.code === 'REAUTH_ACCOUNT_MISMATCH') {
        if (res.payload?.code === 'REAUTH_REQUIRED' || res.payload?.code === 'REAUTH_ACCOUNT_MISMATCH') {
          clearPendingOAuthContext();
          oauthAuthorizeState.queryKey = null;
          loadOAuthAuthorizeClientInfo();
          return;
        }
        showOAuthTimeoutState(t('errSessionTimedOutRelogin'));
        return;
      }
      if (!res.ok || !res.payload?.success || !res.payload?.data?.redirectUrl) {
        showOAuthErrorState(resolveApiError(res.payload, 'errServerError'));
        return;
      }
      clearOAuthConsentTimer();
      clearPendingOAuthContext();
      window.location.href = res.payload.data.redirectUrl;
    } catch {
      showOAuthErrorState(t('errNetwork'));
    }
  });
}

async function finishAuthAndNavigate(authData = null) {
  const pendingCtx = getPendingOAuthContext();
  if (pendingCtx?.mode === 'internal_stepup') {
    accountStepUp = {
      purpose: pendingCtx.purpose,
      token: authData?.stepUpToken || null,
      twoFactor: null
    };
    clearPendingOAuthContext();
    navigate(pendingCtx.returnUrl || pendingCtx.cancelUrl || '/personal-info');
    return;
  }

  if (pendingCtx?.reauthMode && pendingCtx?.authorizeParams) {
    try {
      const res = await submitOAuthApproveRequest(pendingCtx.authorizeParams, pendingCtx.reauthTicket || null);
      if (res.ok && res.payload?.success && res.payload?.data?.redirectUrl) {
        clearOAuthConsentTimer();
        clearPendingOAuthContext();
        window.location.href = res.payload.data.redirectUrl;
        return;
      }
      setBanner(resolveApiError(res.payload, 'errServerError'));
      return;
    } catch {
      setBanner(t('errNetwork'));
      return;
    }
  }

  if (pendingCtx?.returnUrl) {
    markPendingOAuthLoginCompleted();
    clearPendingOAuthReturnUrl();
    oauthAuthorizeState.queryKey = null;
    navigate(pendingCtx.returnUrl);
    return;
  }
  navigate(consumePendingOAuthReturnUrl() || '/personal-info');
}

function getActiveReauthTicketId() {
  const pendingCtx = getPendingOAuthContext();
  return pendingCtx && pendingCtx.requiresLogin && pendingCtx.reauthTicket ? pendingCtx.reauthTicket : null;
}

function isOAuthAuthorizePath(path) {
  return path === '/oauth/authorize' || path === '/authorize';
}

function chooseDefaultLoginMethod(methods) {
  if (methods?.passkey && isPasskeySupportedClient()) {
    return 'passkey';
  }
  if (methods?.authenticator) {
    return 'authenticator';
  }
  return 'password';
}

function renderLoginContainer(animateStep = true, direction = 'next') {
  loginDraft.direction = direction;
  const container = document.getElementById('login-card-container');
  if (!container) {
    render();
    return;
  }
  container.innerHTML = renderLoginCardInner(animateStep);
  bindLinkEvents(container);
  bindLoginEvents();
}

function goLoginStep(targetStep, direction = 'next', animateStep = true) {
  loginDraft.step = targetStep;
  loginDraft.methodMenuOpen = false;
  renderLoginContainer(animateStep, direction);

  if (targetStep === 2) {
    if (loginDraft.activeMethod === 'passkey') {
      triggerPasskeyLoginStep();
    } else if (loginDraft.activeMethod === 'password') {
      document.getElementById('login-password')?.focus();
    } else if (loginDraft.activeMethod === 'authenticator') {
      document.getElementById('login-auth-code')?.focus();
    } else if (loginDraft.activeMethod === 'email') {
      document.getElementById('login-email-code')?.focus();
    }
  } else if (targetStep === 1) {
    document.getElementById('login-identifier')?.focus();
  }
}

async function discoverLoginAccount(identifier, { autoLockReauth = false } = {}) {
  const pendingCtx = getPendingOAuthContext();
  const isInternalStepUp = pendingCtx?.mode === 'internal_stepup' && Boolean(pendingCtx?.purpose);
  const reauthTicket = isInternalStepUp ? null : getActiveReauthTicketId();
  loginDraft.discovering = true;
  if (!autoLockReauth) {
    const submitBtn = document.getElementById('login-submit-btn');
    if (submitBtn) submitBtn.disabled = true;
  }

  try {
    const existingBanner = document.getElementById('status-banner');
    const preservedErrorBanner =
      autoLockReauth && existingBanner?.classList.contains('visible') && existingBanner?.classList.contains('error')
        ? existingBanner.textContent
        : '';

    const res = await apiRequest('/api/v1/auth/login/discover', {
      method: 'POST',
      body: JSON.stringify({
        identifier: autoLockReauth ? null : identifier,
        reauthTicket,
        stepUpPurpose: isInternalStepUp ? pendingCtx.purpose : null
      })
    });
    loginDraft.discovering = false;
    if (!res.ok || !res.payload?.success) {
      if (isInternalStepUp && res.status === 401) {
        clearPendingOAuthContext();
        redirectToReloginWithTimeout();
        return false;
      }
      if (!autoLockReauth) {
        setBanner(resolveApiError(res.payload, 'errLoginFailed'));
      } else {
        const submitBtn = document.getElementById('login-submit-btn');
        if (submitBtn) submitBtn.disabled = false;
        setBanner(resolveApiError(res.payload, 'errLoginFailed'));
      }
      return false;
    }

    const data = res.payload.data;
    const defaultMethod = chooseDefaultLoginMethod(data.methods);
    loginDraft = {
      ...createInitialLoginDraft(),
      step: 2,
      direction: 'next',
      identifier: identifier || '',
      loginToken: data.loginToken,
      accountDisplay: data.accountDisplay,
      methods: data.methods || { passkey: false, authenticator: false, password: true, email: false },
      activeMethod: defaultMethod,
      passkeyOptions: data.passkeyOptions || null,
      passkeyState: defaultMethod === 'passkey' ? 'pending' : 'idle',
      emailSent: false,
      methodMenuOpen: false,
      discovering: false
    };

    goLoginStep(2, 'next', !autoLockReauth);
    if (preservedErrorBanner) {
      setBanner(preservedErrorBanner, 'error');
    }
    return true;
  } catch {
    loginDraft.discovering = false;
    if (!autoLockReauth) {
      setBanner(t('errNetwork'));
    }
    return false;
  } finally {
    const submitBtn = document.getElementById('login-submit-btn');
    if (submitBtn) submitBtn.disabled = false;
  }
}

async function sendLoginEmailCode() {
  if (!loginDraft.loginToken) {
    return;
  }
  const resendLink = document.getElementById('login-email-resend-link');
  if (resendLink) resendLink.disabled = true;

  try {
    const res = await apiRequest('/api/v1/auth/login/email-code/send', {
      method: 'POST',
      body: JSON.stringify({
        loginToken: loginDraft.loginToken,
        language: currentLang
      })
    });
    if (!res.ok || !res.payload?.success) {
      if (res.status === 429 && res.payload?.data?.retryAfterSeconds) {
        startEmailCooldown(res.payload.data.retryAfterSeconds);
      } else if (resendLink) {
        resendLink.disabled = false;
      }
      setBanner(resolveApiError(res.payload, 'errEmailSendFailed'));
      return;
    }

    loginDraft.emailSent = true;
    startEmailCooldown(res.payload?.data?.cooldownSeconds || 60);
    clearBanner();
  } catch {
    if (resendLink) resendLink.disabled = false;
    setBanner(t('errNetwork'));
  }
}

async function triggerPasskeyLoginStep() {
  if (!loginDraft.loginToken) {
    return;
  }
  if (!isPasskeySupportedClient()) {
    setBanner(t('secPasskeyUnsupported'));
    return;
  }

  loginDraft.passkeyState = 'pending';
  const continueBtn = document.getElementById('login-continue-btn');
  if (continueBtn) continueBtn.disabled = true;

  const reauthTicket = getActiveReauthTicketId();
  const capturedToken = loginDraft.loginToken;

  try {
    let options = loginDraft.passkeyOptions;
    loginDraft.passkeyOptions = null;

    if (!options) {
      const optRes = await apiRequest('/api/v1/auth/passkey/options', {
        method: 'POST',
        body: JSON.stringify({
          loginToken: capturedToken,
          reauthTicket
        })
      });
      if (loginDraft.loginToken !== capturedToken || loginDraft.activeMethod !== 'passkey') {
        return;
      }
      if (!optRes.ok || !optRes.payload?.success) {
        loginDraft.passkeyState = 'failed';
        renderLoginContainer(false, loginDraft.direction);
        setBanner(resolveApiError(optRes.payload, 'secPasskeyFailed'));
        return;
      }
      options = optRes.payload.data;
    }

    let assertion;
    try {
      assertion = await getPasskeyAssertionClient(options);
    } catch {
      if (loginDraft.loginToken !== capturedToken || loginDraft.activeMethod !== 'passkey') {
        return;
      }
      loginDraft.passkeyState = 'failed';
      renderLoginContainer(false, loginDraft.direction);
      setBanner(t('secPasskeyFailed'));
      return;
    }

    if (loginDraft.loginToken !== capturedToken || loginDraft.activeMethod !== 'passkey') {
      return;
    }

    const verifyRes = await apiRequest('/api/v1/auth/passkey/verify', {
      method: 'POST',
      body: JSON.stringify({
        ...assertion,
        loginToken: capturedToken,
        reauthTicket
      })
    });
    if (!verifyRes.ok || !verifyRes.payload?.success) {
      loginDraft.passkeyState = 'failed';
      renderLoginContainer(false, loginDraft.direction);
      setBanner(resolveApiError(verifyRes.payload, 'secPasskeyFailed'));
      return;
    }

    currentUser = verifyRes.payload.data.user;
    authChecked = true;
    loginChallenge = null;
    loginDraft = createInitialLoginDraft();
    await finishAuthAndNavigate(verifyRes.payload.data);
  } catch {
    if (loginDraft.loginToken !== capturedToken || loginDraft.activeMethod !== 'passkey') {
      return;
    }
    loginDraft.passkeyState = 'failed';
    renderLoginContainer(false, loginDraft.direction);
    setBanner(t('errNetwork'));
  }
}

function setLoginMethodMenuState(open) {
  loginDraft.methodMenuOpen = open;
  const wrap = document.getElementById('login-method-menu-wrap');
  const btn = document.getElementById('login-try-another-btn');
  wrap?.classList.toggle('active', open);
  btn?.setAttribute('aria-expanded', open ? 'true' : 'false');
}

function bindLoginEvents() {
  bindPasswordToggleEvents(document.getElementById('login-card-container') || document);

  const step1Form = document.getElementById('login-step1-form');
  if (step1Form) {
    step1Form.addEventListener('submit', async (event) => {
      event.preventDefault();
      const pendingCtx = getPendingOAuthContext();
      const isLockedReauth = Boolean(pendingCtx?.requiresLogin && pendingCtx?.strictUserLock);
      const identifierInput = document.getElementById('login-identifier');
      const identifier = identifierInput ? identifierInput.value.trim() : '';

      if (!isLockedReauth && !identifier) {
        setBanner(t('loginMissingIdentifier'));
        return;
      }

      loginDraft.identifier = identifier;
      await discoverLoginAccount(identifier, { autoLockReauth: false });
    });
  }

  document.getElementById('login-step2-back-btn')?.addEventListener('click', () => {
    loginDraft = {
      ...createInitialLoginDraft(),
      identifier: loginDraft.identifier || '',
      step: 1,
      direction: 'prev'
    };
    renderLoginContainer(true, 'prev');
    document.getElementById('login-identifier')?.focus();
  });

  document.getElementById('login-try-another-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    setLoginMethodMenuState(!loginDraft.methodMenuOpen);
  });

  document.querySelectorAll('[data-login-method]').forEach((btn) => {
    btn.addEventListener('click', (event) => {
      event.stopPropagation();
      const method = btn.getAttribute('data-login-method');
      setLoginMethodMenuState(false);
      if (!method || method === loginDraft.activeMethod) {
        return;
      }

      loginDraft.activeMethod = method;
      if (method === 'passkey') {
        loginDraft.passkeyState = 'pending';
      } else {
        loginDraft.passkeyState = 'idle';
      }

      renderLoginContainer(false, loginDraft.direction);
      if (method === 'passkey') {
        triggerPasskeyLoginStep();
      } else if (method === 'email') {
        document.getElementById('login-email-code')?.focus();
        if (!loginDraft.emailSent && getRemainingEmailCooldownSeconds() === 0) {
          sendLoginEmailCode();
        }
      } else if (method === 'authenticator') {
        document.getElementById('login-auth-code')?.focus();
      } else if (method === 'password') {
        document.getElementById('login-password')?.focus();
      }
    });
  });

  if (loginDraft.step === 2 && loginDraft.activeMethod === 'passkey') {
    document.getElementById('login-continue-btn')?.addEventListener('click', () => {
      if (loginDraft.passkeyState === 'pending') {
        return;
      }
      triggerPasskeyLoginStep();
    });
  }

  document.getElementById('login-email-resend-link')?.addEventListener('click', async () => {
    const link = document.getElementById('login-email-resend-link');
    if (!link || link.disabled) {
      return;
    }
    await sendLoginEmailCode();
  });

  const step2Form = document.getElementById('login-step2-form');
  if (step2Form) {
    step2Form.addEventListener('submit', async (event) => {
      event.preventDefault();
      const continueBtn = document.getElementById('login-continue-btn');
      const reauthTicket = getActiveReauthTicketId();
      const method = loginDraft.activeMethod;

      if (method === 'authenticator') {
        const code = document.getElementById('login-auth-code')?.value.trim() || '';
        if (!/^\d{6}$/.test(code)) {
          setBanner(t('errMissingEmailCode'));
          return;
        }
        continueBtn.disabled = true;
        try {
          const res = await apiRequest('/api/v1/auth/login/authenticator', {
            method: 'POST',
            body: JSON.stringify({
              loginToken: loginDraft.loginToken,
              code,
              reauthTicket
            })
          });
          if (!res.ok || !res.payload?.success) {
            if (res.payload?.code === 'LOGIN_FLOW_EXPIRED') {
              loginDraft = createInitialLoginDraft();
              pendingBanner = { message: resolveApiError(res.payload, 'errSessionTimedOutRelogin'), type: 'error' };
              render();
              return;
            }
            setBanner(resolveApiError(res.payload, 'errLoginFailed'));
            return;
          }
          currentUser = res.payload.data.user;
          authChecked = true;
          loginChallenge = null;
          loginDraft = createInitialLoginDraft();
          await finishAuthAndNavigate(res.payload.data);
        } catch {
          setBanner(t('errNetwork'));
        } finally {
          continueBtn.disabled = false;
        }
        return;
      }

      if (method === 'email') {
        const code = document.getElementById('login-email-code')?.value.trim() || '';
        if (!/^\d{6}$/.test(code)) {
          setBanner(t('errMissingEmailCode'));
          return;
        }
        continueBtn.disabled = true;
        try {
          const res = await apiRequest('/api/v1/auth/login/email-code/verify', {
            method: 'POST',
            body: JSON.stringify({
              loginToken: loginDraft.loginToken,
              code,
              reauthTicket
            })
          });
          if (!res.ok || !res.payload?.success) {
            if (res.payload?.code === 'LOGIN_FLOW_EXPIRED') {
              loginDraft = createInitialLoginDraft();
              pendingBanner = { message: resolveApiError(res.payload, 'errSessionTimedOutRelogin'), type: 'error' };
              render();
              return;
            }
            setBanner(resolveApiError(res.payload, 'errLoginFailed'));
            return;
          }
          currentUser = res.payload.data.user;
          authChecked = true;
          loginChallenge = null;
          loginDraft = createInitialLoginDraft();
          await finishAuthAndNavigate(res.payload.data);
        } catch {
          setBanner(t('errNetwork'));
        } finally {
          continueBtn.disabled = false;
        }
        return;
      }

      const password = document.getElementById('login-password')?.value || '';
      if (!password) {
        setBanner(t('errMissingPasswordOnly'));
        return;
      }

      continueBtn.disabled = true;
      try {
        const res = await apiRequest('/api/v1/auth/login', {
          method: 'POST',
          body: JSON.stringify({
            loginToken: loginDraft.loginToken,
            password,
            reauthTicket
          })
        });
        if (!res.ok || !res.payload?.success) {
          if (res.payload?.code === 'LOGIN_FLOW_EXPIRED') {
            loginDraft = createInitialLoginDraft();
            pendingBanner = { message: resolveApiError(res.payload, 'errSessionTimedOutRelogin'), type: 'error' };
            render();
            return;
          }
          setBanner(resolveApiError(res.payload, 'errLoginFailed'));
          return;
        }

        if (res.payload?.data?.requiresTwoFactor) {
          loginChallenge = {
            method: res.payload.data.method,
            challengeToken: res.payload.data.challengeToken,
            maskedEmail: res.payload.data.maskedEmail || '',
            reauthTicket
          };
          if (loginChallenge.method === 'email' && res.payload.data.cooldownSeconds) {
            startEmailCooldown(res.payload.data.cooldownSeconds);
          }
          renderLoginContainer(true, 'next');
          return;
        }

        currentUser = res.payload.data.user;
        authChecked = true;
        loginChallenge = null;
        loginDraft = createInitialLoginDraft();
        await finishAuthAndNavigate(res.payload.data);
      } catch {
        setBanner(t('errNetwork'));
      } finally {
        continueBtn.disabled = false;
      }
    });
  }

  document.getElementById('oauth-reauth-cancel-btn')?.addEventListener('click', async () => {
    const cancelBtn = document.getElementById('oauth-reauth-cancel-btn');
    const pendingCtx = getPendingOAuthContext();
    if (pendingCtx?.mode === 'internal_stepup') {
      const cancelTarget = pendingCtx.cancelUrl || '/personal-info';
      clearPendingOAuthContext();
      loginChallenge = null;
      loginDraft = createInitialLoginDraft();
      accountStepUp = { purpose: null, token: null, twoFactor: null };
      navigate(cancelTarget);
      return;
    }
    if (!pendingCtx?.clientId || !pendingCtx?.redirectUri) {
      clearPendingOAuthContext();
      navigate('/personal-info');
      return;
    }
    if (cancelBtn) cancelBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/oauth/deny', {
        method: 'POST',
        body: JSON.stringify({
          clientId: pendingCtx.clientId,
          redirectUri: pendingCtx.redirectUri,
          state: pendingCtx.state || '',
          reauthTicket: pendingCtx.reauthTicket || null
        })
      });
      clearPendingOAuthContext();
      if (res.ok && res.payload?.data?.redirectUrl) {
        window.location.href = res.payload.data.redirectUrl;
        return;
      }
    } catch {

    }
    clearPendingOAuthContext();
    navigate('/personal-info');
  });

  document.getElementById('login-2fa-back-btn')?.addEventListener('click', () => {
    loginChallenge = null;
    if (loginDraft.step === 2 && loginDraft.loginToken) {
      renderLoginContainer(true, 'prev');
    } else {
      loginDraft = createInitialLoginDraft();
      render();
    }
  });

  document.getElementById('login-2fa-resend-link')?.addEventListener('click', async () => {
    const link = document.getElementById('login-2fa-resend-link');
    if (!loginChallenge || !link || link.disabled) {
      return;
    }
    link.disabled = true;
    try {
      const res = await apiRequest('/api/v1/auth/login/2fa/resend', {
        method: 'POST',
        body: JSON.stringify({
          challengeToken: loginChallenge.challengeToken,
          language: currentLang
        })
      });
      if (!res.ok || !res.payload?.success) {
        if (res.status === 429 && res.payload?.data?.retryAfterSeconds) {
          startEmailCooldown(res.payload.data.retryAfterSeconds);
        } else {
          link.disabled = false;
        }
        setBanner(resolveApiError(res.payload, 'errEmailSendFailed'));
        return;
      }
      startEmailCooldown(res.payload?.data?.cooldownSeconds || 60);
      clearBanner();
    } catch {
      link.disabled = false;
      setBanner(t('errNetwork'));
    }
  });

  document.getElementById('login-2fa-form')?.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (!loginChallenge) {
      return;
    }
    const code = document.getElementById('login-2fa-code')?.value.trim() || '';
    const submitBtn = document.getElementById('login-2fa-submit-btn');
    if (!/^\d{6}$/.test(code)) {
      setBanner(t('errMissingEmailCode'));
      return;
    }

    submitBtn.disabled = true;
    try {
      const res = await apiRequest('/api/v1/auth/login/verify-2fa', {
        method: 'POST',
        body: JSON.stringify({
          challengeToken: loginChallenge.challengeToken,
          code,
          reauthTicket: loginChallenge.reauthTicket || getActiveReauthTicketId()
        })
      });
      if (!res.ok || !res.payload?.success) {
        if (res.payload?.code === 'TWO_STEP_EXPIRED' || res.status === 401) {
          loginChallenge = null;
          pendingBanner = { message: t('errSessionTimedOutRelogin'), type: 'error' };
          render();
          return;
        }
        setBanner(resolveApiError(res.payload, 'errLoginFailed'));
        return;
      }

      currentUser = res.payload.data.user;
      authChecked = true;
      loginChallenge = null;
      loginDraft = createInitialLoginDraft();
      await finishAuthAndNavigate(res.payload.data);
    } catch {
      setBanner(t('errNetwork'));
    } finally {
      submitBtn.disabled = false;
    }
  });
}

function bindEvents() {
  bindLinkEvents(document);

  document.getElementById('lang-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    setLangMenuState(!langMenuOpen);
  });

  document.querySelectorAll('[data-lang]').forEach((el) => {
    el.addEventListener('click', (event) => {
      event.stopPropagation();
      const nextLang = el.getAttribute('data-lang');
      if (nextLang) {
        switchLanguage(nextLang);
      }
    });
  });

  document.getElementById('account-btn')?.addEventListener('click', (event) => {
    event.stopPropagation();
    setAccountMenuState(!accountMenuOpen);
  });

  document.getElementById('menu-logout-btn')?.addEventListener('click', openLogoutConfirmModal);

  const hamburgerBtn = document.getElementById('hamburger-btn');
  const overlay = document.getElementById('sidebar-overlay');
  hamburgerBtn?.addEventListener('click', toggleSidebar);
  overlay?.addEventListener('click', () => setSidebarState(false));

  document.getElementById('sidebar-logout-btn')?.addEventListener('click', openLogoutConfirmModal);

  if (document.getElementById('login-card-container')) {
    bindLoginEvents();
  }

  if (document.getElementById('register-card-container')) {
    bindRegisterEvents();
  }
  if (
    document.getElementById('oauth-approve-btn') ||
    document.getElementById('oauth-deny-btn') ||
    document.getElementById('oauth-relogin-btn') ||
    document.getElementById('oauth-retry-btn')
  ) {
    bindOAuthAuthorizeEvents();
  }
  if (document.querySelector('.pi-container')) {
    bindPersonalInfoEvents();
    bindSecurityEvents();
  }
}

const PERSONAL_INFO_ROUTES = new Set([
  '/personal-info',
  '/personal-info/name',
  '/personal-info/name/edit',
  '/personal-info/name/username',
  '/personal-info/gender',
  '/personal-info/email',
  '/personal-info/email/edit',
  '/personal-info/birthday',
  '/personal-info/language'
]);

const SECURITY_ROUTES = new Set([
  '/security',
  '/security/activity',
  '/security/two-step-verification',
  '/security/passkeys',
  '/security/password',
  '/security/authenticator',
  '/security/devices'
]);

const INFO_CONTROL_ROUTES = new Set([
  '/information-control',
  '/information-control/delete-account'
]);

const NOTIFICATION_ROUTES = new Set([
  '/notifications'
]);

async function render() {
  clearModalImmediate();
  await ensureAuthLoaded();
  const path = window.location.pathname.toLowerCase();
  if (path !== '/policy') {
    policyViewLang = null;
  }
  document.documentElement.lang = getEffectiveUiLanguage();

  let pendingAdminDeleteModal = false;
  if (path === '/policy') {

  } else if (!currentUser && path !== '/login' && path !== '/register' && !isOAuthAuthorizePath(path)) {
    if (SECURITY_ROUTES.has(path)) {
      savePendingOAuthReturnUrl(window.location.pathname + window.location.search);
    }
    window.history.replaceState({}, '', '/login');
  } else if (currentUser) {
    if (path === '/personal-info/password') {
      window.history.replaceState({}, '', '/security/password');
    }

    const rawPath = window.location.pathname.toLowerCase();
    if (rawPath === '/information-control/delete-account' && currentUser.isAdmin) {
      window.history.replaceState({}, '', '/information-control');
      pendingAdminDeleteModal = true;
    }

    const normalizedPath = window.location.pathname.toLowerCase();
    const internalStepUpPurpose =
      normalizedPath === '/security/password'
        ? 'change_password'
        : normalizedPath === '/information-control/delete-account'
          ? 'delete_account'
          : null;

    if (
      internalStepUpPurpose &&
      (accountStepUp.purpose !== internalStepUpPurpose || !accountStepUp.token)
    ) {
      const cancelUrl = internalStepUpPurpose === 'change_password' ? '/security' : '/information-control';
      savePendingOAuthContext({
        mode: 'internal_stepup',
        purpose: internalStepUpPurpose,
        returnUrl: normalizedPath,
        cancelUrl,
        requiresLogin: true,
        reauthMode: true,
        strictUserLock: true,
        clientInfo: { displayName: getBrandName(), iconUrl: null },
        hint: {
          displayName: currentUser.username || formatUserDisplayName(currentUser) || '-',
          email: currentUser.email || '',
          locked: true
        }
      });
      loginChallenge = null;
      loginDraft = createInitialLoginDraft();
      window.history.replaceState({}, '', '/login');
    } else if (isOAuthAuthorizePath(normalizedPath)) {

    } else if (normalizedPath === '/login' && getPendingOAuthContext()?.requiresLogin) {

    } else {
      if (getPendingOAuthContext()?.mode === 'internal_stepup') {
        clearPendingOAuthContext();
      }
      const isRegisterWelcome = normalizedPath === '/register' && registerDraft.step === 7;
      if (
        !isRegisterWelcome &&
        !PERSONAL_INFO_ROUTES.has(normalizedPath) &&
        !SECURITY_ROUTES.has(normalizedPath) &&
        !NOTIFICATION_ROUTES.has(normalizedPath) &&
        !INFO_CONTROL_ROUTES.has(normalizedPath)
      ) {
        window.history.replaceState({}, '', '/personal-info');
      }
    }
  }

  const activePath = window.location.pathname.toLowerCase();
  if (activePath === '/policy') {
    appRoot.innerHTML = renderPolicyView();
  } else if (activePath === '/register') {
    appRoot.innerHTML = renderRegisterView();
  } else if (isOAuthAuthorizePath(activePath)) {
    appRoot.innerHTML = renderOAuthAuthorizeView();
  } else if (activePath === '/login' || !currentUser) {
    appRoot.innerHTML = renderLoginView();
  } else if (SECURITY_ROUTES.has(activePath)) {
    appRoot.innerHTML = renderSecurityView(activePath);
  } else if (NOTIFICATION_ROUTES.has(activePath)) {
    appRoot.innerHTML = renderNotificationsView();
  } else if (INFO_CONTROL_ROUTES.has(activePath)) {
    appRoot.innerHTML = renderInfoControlView(activePath);
  } else {
    appRoot.innerHTML = renderPersonalInfoView(activePath);
  }

  if (!isOAuthAuthorizePath(activePath)) {
    clearOAuthConsentTimer();
  }

  bindEvents();

  if (pendingBanner) {
    setBanner(pendingBanner.message, pendingBanner.type);
    pendingBanner = null;
  }

  if (activePath === '/policy' || (activePath === '/register' && registerDraft.step === 0)) {
    loadPolicyDocument(getEffectiveUiLanguage());
  }

  if (isOAuthAuthorizePath(activePath)) {
    const queryKey = window.location.search;
    if (oauthAuthorizeState.queryKey !== queryKey) {
      loadOAuthAuthorizeClientInfo();
    }
  } else if (activePath === '/login' || (!currentUser && activePath !== '/register' && activePath !== '/policy')) {
    const oauthCtx = getPendingOAuthContext();
    if (
      oauthCtx?.requiresLogin &&
      oauthCtx?.strictUserLock &&
      !loginDraft.loginToken &&
      !loginDraft.discovering &&
      !loginChallenge
    ) {
      discoverLoginAccount(null, { autoLockReauth: true });
    }
  } else if (currentUser && SECURITY_ROUTES.has(activePath) && activePath !== '/security/password') {
    loadSecurityRouteData(activePath);
  } else if (currentUser && NOTIFICATION_ROUTES.has(activePath)) {
    bindNotificationsEvents();
    loadNotificationsData();
  }

  if (pendingAdminDeleteModal) {
    openAdminDeleteBlockedModal();
  }
}

document.addEventListener('click', (event) => {
  if (langMenuOpen) {
    const switcher = document.getElementById('lang-switcher');
    if (switcher && !switcher.contains(event.target)) {
      setLangMenuState(false);
    }
  }

  if (accountMenuOpen) {
    const accountSwitcher = document.getElementById('account-switcher');
    if (accountSwitcher && !accountSwitcher.contains(event.target)) {
      setAccountMenuState(false);
    }
  }

  if (genderMenuOpen) {
    const genderWrap = document.getElementById('gender-select-wrap');
    if (genderWrap && !genderWrap.contains(event.target)) {
      setGenderMenuState(false);
    }
  }

  if (loginDraft.methodMenuOpen) {
    const loginMethodWrap = document.getElementById('login-method-menu-wrap');
    if (loginMethodWrap && !loginMethodWrap.contains(event.target)) {
      setLoginMethodMenuState(false);
    }
  }

  if (datePickerState.open) {
    const dateWrap = document.getElementById('date-picker-wrap');
    if (dateWrap && !dateWrap.contains(event.target)) {
      setDatePickerOpen(false);
    }
  }
});

window.addEventListener('popstate', () => {
  sidebarOpen = false;
  langMenuOpen = false;
  accountMenuOpen = false;
  genderMenuOpen = false;
  datePickerState.open = false;
  clearModalImmediate();
  render();
});

registerServiceWorker();
render();
