async function request(path, options = {}) {
  const opts = {
    credentials: 'same-origin',
    headers: { ...(options.headers || {}) },
    ...options
  };

  if (opts.body && !(opts.body instanceof FormData) && typeof opts.body !== 'string') {
    opts.headers['Content-Type'] = 'application/json';
    opts.body = JSON.stringify(opts.body);
  }

  const res = await fetch(`/api/admin/v1${path}`, opts);
  let json = null;
  try {
    json = await res.json();
  } catch {
    json = null;
  }

  return {
    ok: res.ok && (json ? json.success !== false : true),
    status: res.status,
    code: json?.code || (res.ok ? 'OK' : 'HTTP_ERROR'),
    message: json?.message || (res.ok ? '' : `HTTP ${res.status}`),
    data: json?.data ?? null
  };
}

export const api = {
  getSetupStatus: () => request('/setup/status'),
  initAdmin: (payload) => request('/setup/init-admin', { method: 'POST', body: payload }),
  getMe: () => request('/auth/me'),
  logout: () => request('/auth/logout', { method: 'POST' }),

  getStatus: () => request('/status'),
  setServerLanguage: (language) => request('/config/language', { method: 'PUT', body: { language } }),

  getStyle: () => request('/style'),
  saveStyle: (payload) => request('/style', { method: 'PUT', body: payload }),
  resetStyle: () => request('/style/reset', { method: 'POST' }),
  uploadFavicon: (file) => {
    const fd = new FormData();
    fd.append('file', file);
    return request('/favicon', { method: 'POST', body: fd });
  },
  resetFavicon: () => request('/favicon', { method: 'DELETE' }),

  getEmailConfig: () => request('/email/config'),
  saveSmtp: (payload) => request('/email/smtp', { method: 'PUT', body: payload }),
  sendTestEmail: (payload) => request('/email/smtp/test', { method: 'POST', body: payload }),
  saveNotifications: (payload) => request('/email/notifications', { method: 'PUT', body: payload }),
  saveEmailTheme: (payload) => request('/email/theme', { method: 'PUT', body: payload }),
  resetEmailTheme: () => request('/email/theme/reset', { method: 'POST' }),

  getPolicy: () => request('/policy'),
  savePolicy: (payload) => request('/policy', { method: 'PUT', body: payload }),
  resetPolicy: () => request('/policy/reset', { method: 'POST' }),

  getOAuthEndpoints: () => request('/oauth/endpoints'),
  listOAuthApps: (q = '') => request(`/oauth/apps${q ? `?q=${encodeURIComponent(q)}` : ''}`),
  createOAuthApp: (payload) => request('/oauth/apps', { method: 'POST', body: payload }),
  updateOAuthApp: (id, payload) => request(`/oauth/apps/${encodeURIComponent(id)}`, { method: 'PUT', body: payload }),
  deleteOAuthApp: (id) => request(`/oauth/apps/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  moveOAuthApp: (id, direction) => request(`/oauth/apps/${encodeURIComponent(id)}/move`, { method: 'POST', body: { direction } }),
  generateOAuthCredentials: () => request('/oauth/generate-credentials', { method: 'POST' }),

  listUsers: (q = '') => request(`/users${q ? `?q=${encodeURIComponent(q)}` : ''}`),
  createUser: (payload) => request('/users', { method: 'POST', body: payload }),
  updateUser: (id, payload) => request(`/users/${encodeURIComponent(id)}`, { method: 'PUT', body: payload }),
  deleteUser: (id) => request(`/users/${encodeURIComponent(id)}`, { method: 'DELETE' }),

  getNetworkConfig: () => request('/config/network'),
  saveNetworkConfig: (payload) => request('/config/network', { method: 'PUT', body: payload })
};
