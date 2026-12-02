import { useEffect, useState } from 'react'
import './App.css'

const API = import.meta.env.VITE_API_BASE_URL || 'http://localhost:8080'

async function apiRequest(path, token, options = {}, onResponse) {
  const response = await fetch(`${API}${path}`, {
    ...options,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}), ...options.headers },
  })
  if (response.status === 401 || response.status === 403) throw new Error('Yetki gerekli')
  if (!response.ok) {
    const body = await response.json().catch(() => null)
    throw new Error(body?.message || body?.error || body || `İstek başarısız (${response.status})`)
  }
  onResponse?.(response)
  return response.status === 204 ? null : response.json()
}

function Icon({ children, className = '' }) {
  return <span className={`icon ${className}`} aria-hidden="true">{children}</span>
}

function App() {
  const [tab, setTab] = useState('companies')
  const [companies, setCompanies] = useState([])
  const [totalCompanies, setTotalCompanies] = useState(0)
  const [highRiskCompanies, setHighRiskCompanies] = useState(0)
  const [companyPage, setCompanyPage] = useState(1)
  const [totalCompanyPages, setTotalCompanyPages] = useState(1)
  const [companyReadInfo, setCompanyReadInfo] = useState(null)
  const [backends, setBackends] = useState(null)
  const [searchResults, setSearchResults] = useState(null)
  const [searchInfo, setSearchInfo] = useState(null)
  const [searchRevision, setSearchRevision] = useState(0)
  const [jobs, setJobs] = useState([])
  const [errors, setErrors] = useState([])
  const [selectedJob, setSelectedJob] = useState(null)
  const [search, setSearch] = useState('')
  const [modal, setModal] = useState(null)
  const [authOpen, setAuthOpen] = useState(false)
  const [credentials, setCredentials] = useState({
    clientId: localStorage.getItem('ia_client') || 'integration-assistant-swagger',
    clientSecret: localStorage.getItem('ia_secret') || 'deneme-secret',
  })
  const [token, setToken] = useState(localStorage.getItem('ia_token') || '')
  const [toast, setToast] = useState('')
  const [chat, setChat] = useState([
    { role: 'assistant', text: 'Merhaba! Şirketler ve senkronizasyon işleri hakkında sorabilirsiniz.' },
  ])
  const [prompt, setPrompt] = useState('')
  const [busy, setBusy] = useState(false)

  async function api(path, options = {}) {
    return apiRequest(path, token, options)
  }

  async function login(event) {
    event?.preventDefault()
    const body = new URLSearchParams({
      grant_type: 'client_credentials',
      client_id: credentials.clientId,
      client_secret: credentials.clientSecret,
    })
    const response = await fetch(`${API}/connect/token`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body,
    })
    const data = await response.json()
    if (!response.ok) throw new Error(data.error_description || 'Kimlik doğrulanamadı')
    localStorage.setItem('ia_token', data.access_token)
    localStorage.setItem('ia_client', credentials.clientId)
    localStorage.setItem('ia_secret', credentials.clientSecret)
    setToken(data.access_token)
    setAuthOpen(false)
    notify('Bağlantı doğrulandı')
  }

  function notify(message) {
    setToast(message)
    window.setTimeout(() => setToast(''), 2600)
  }

  async function loadCompanies(page = companyPage) {
    try {
      const result = await api(`/api/company/page?page=${page}&pageSize=100`)
      setCompanies(result.items)
      setTotalCompanies(result.totalCount)
      setHighRiskCompanies(result.highRiskCount)
      setCompanyPage(result.page)
      setTotalCompanyPages(result.totalPages)
      setCompanyReadInfo({
        source: result.dataSource,
        cacheHit: result.cacheHit,
        durationMilliseconds: result.durationMilliseconds,
      })
      setSearchRevision(revision => revision + 1)
    } catch (error) { handleError(error) }
  }
  async function loadJobs() {
    try { setJobs(await api('/api/sync/jobs')) } catch (error) { handleError(error) }
  }
  function handleError(error) {
    if (error.message === 'Yetki gerekli') setAuthOpen(true)
    notify(error.message)
  }

  useEffect(() => { loadCompanies(companyPage); loadJobs() }, [token, companyPage])
  useEffect(() => {
    let active = true
    apiRequest('/api/settings/backends', token)
      .then(settings => { if (active) setBackends(settings) })
      .catch(error => {
        if (active) {
          if (error.message === 'Yetki gerekli') setAuthOpen(true)
          notify(error.message)
        }
      })
    return () => { active = false }
  }, [token])
  useEffect(() => {
    const query = search.trim()
    if (!query) return

    let active = true
    const timer = window.setTimeout(async () => {
      try {
        const results = await apiRequest(
          `/api/search?q=${encodeURIComponent(query)}&limit=100&type=company`,
          token,
          {},
          response => {
            if (active) {
              setSearchInfo({
                backend: response.headers.get('X-Search-Backend'),
                durationMilliseconds: response.headers.get('X-Search-Duration-Ms'),
              })
            }
          },
        )
        if (active) {
          setSearchResults({
            query,
            token,
            revision: searchRevision,
            items: results
              .filter(result => result.documentType === 'company')
              .map(result => ({
                id: result.companyId,
                domain: result.domain,
                score: result.score,
                lastSuccessfulSyncAt: result.lastSuccessfulSyncAt,
              })),
          })
        }
      } catch (error) {
        if (active) {
          setSearchResults({ query, token, items: [] })
          setSearchInfo(null)
          if (error.message === 'Yetki gerekli') setAuthOpen(true)
          setToast(error.message)
          window.setTimeout(() => setToast(''), 2600)
        }
      }
    }, 250)

    return () => {
      active = false
      window.clearTimeout(timer)
    }
  }, [search, searchRevision, token, backends?.elasticsearchEnabled])
  useEffect(() => {
    if (!selectedJob) return
    api(`/api/sync/jobs/${selectedJob}/errors`).then(setErrors).catch(handleError)
  }, [selectedJob])

  async function submitCompany(event) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const payload = { domain: form.get('domain'), score: Number(form.get('score')) }
    setBusy(true)
    try {
      if (modal.company) await api(`/api/company/${modal.company.id}`, { method: 'PUT', body: JSON.stringify(payload) })
      else await api('/api/company', { method: 'POST', body: JSON.stringify(payload) })
      setModal(null)
      notify(modal.company ? 'Şirket güncellendi' : 'Şirket eklendi')
      await loadCompanies()
    } catch (error) { handleError(error) } finally { setBusy(false) }
  }

  async function deleteCompany(company) {
    if (!window.confirm(`${company.domain} silinsin mi?`)) return
    try {
      await api(`/api/company/${company.id}`, { method: 'DELETE' })
      notify('Şirket silindi')
      await loadCompanies()
    } catch (error) { handleError(error) }
  }

  async function triggerSync() {
    try {
      await api('/api/sync/trigger', { method: 'POST', body: '{}' })
      notify('Senkronizasyon başlatıldı')
      await loadJobs()
    } catch (error) { handleError(error) }
  }

  async function retryRecord(sourceRecordId) {
    try {
      await api(`/api/sync/retry/${encodeURIComponent(sourceRecordId)}`, { method: 'POST', body: '{}' })
      notify('Yeniden deneme başlatıldı')
    } catch (error) { handleError(error) }
  }

  async function setBackendEnabled(backend, enabled) {
    setBusy(true)
    try {
      const settings = await api(`/api/settings/backends/${backend}`, {
        method: 'PUT',
        body: JSON.stringify({ enabled }),
      })
      setBackends(current => ({ ...current, ...settings }))
      notify(`${backend === 'redis' ? 'Redis' : 'Elasticsearch'} ${enabled ? 'açıldı' : 'kapatıldı'}`)
      if (backend === 'redis') await loadCompanies(companyPage)
      if (backend === 'elasticsearch') {
        setSearchResults(null)
        setSearchInfo(null)
      }
    } catch (error) {
      handleError(error)
    } finally {
      setBusy(false)
    }
  }

  async function sendChat(event) {
    event.preventDefault()
    if (!prompt.trim()) return
    const message = prompt.trim()
    setPrompt('')
    setChat(current => [...current, { role: 'user', text: message }])
    setBusy(true)
    try {
      const data = await api('/api/chat', { method: 'POST', body: JSON.stringify({ prompt: message }) })
      setChat(current => [...current, { role: 'assistant', text: data.answer }])
    } catch (error) {
      setChat(current => [...current, { role: 'assistant', text: error.message }])
      handleError(error)
    } finally { setBusy(false) }
  }

  const query = search.trim()
  const hasSearchResults = searchResults?.query === query
    && searchResults?.token === token
    && searchResults?.revision === searchRevision
  const visibleCompanies = query ? (hasSearchResults ? searchResults.items : []) : companies
  const searching = query && !hasSearchResults
  const completed = jobs.filter(job => job.status === 'Completed').length

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-mark"><span></span></div>
          <div><strong>Integri</strong><small>Assistant</small></div>
        </div>
        <nav>
          <button className={tab === 'companies' ? 'active' : ''} onClick={() => setTab('companies')}>
            <Icon>◫</Icon><span>Şirketler</span>
          </button>
          <button className={tab === 'sync' ? 'active' : ''} onClick={() => setTab('sync')}>
            <Icon>⟳</Icon><span>Senkronizasyon</span>
          </button>
          <button className={tab === 'chat' ? 'active' : ''} onClick={() => setTab('chat')}>
            <Icon>◌</Icon><span>AI Asistan</span>
          </button>
          <button className={tab === 'backends' ? 'active' : ''} onClick={() => setTab('backends')}>
            <Icon>⚙</Icon><span>Servis kipleri</span>
          </button>
        </nav>
        <button className="connection" onClick={() => setAuthOpen(true)}>
          <span className={token ? 'online' : 'offline'}></span>
          <div><small>API bağlantısı</small><strong>{token ? 'Bağlı' : 'Bağlantı bekleniyor'}</strong></div>
        </button>
      </aside>

      <main>
        <header className="topbar">
          <div>
            <p>Çalışma Alanı</p>
            <h1>{tab === 'companies' ? 'Şirketler' : tab === 'sync' ? 'Senkronizasyon' : tab === 'backends' ? 'Servis kipleri' : 'AI Asistan'}</h1>
          </div>
          {tab === 'companies' && (
            <button className="primary" onClick={() => setModal({ company: null })}><span>＋</span> Şirket ekle</button>
          )}
          {tab === 'sync' && (
            <button className="primary" onClick={triggerSync}><span>⟳</span> Senkronizasyonu başlat</button>
          )}
        </header>

        {tab === 'companies' && (
          <section className="content">
            <div className="stats">
              <article><span className="stat-icon green">◫</span><div><small>Toplam şirket</small><strong>{totalCompanies.toLocaleString('tr-TR')}</strong></div></article>
              <article><span className="stat-icon amber">⚠</span><div><small>Yüksek risk</small><strong>{highRiskCompanies.toLocaleString('tr-TR')}</strong></div></article>
              <article><span className="stat-icon blue">✓</span><div><small>Tamamlanan iş</small><strong>{completed}</strong></div></article>
            </div>
            <div className="card">
              <div className="card-toolbar">
                <div>
                  <h2>Şirket listesi</h2>
                  {!query && companyReadInfo && (
                    <small className="request-info">
                      Kaynak: {companyReadInfo.source}
                      {companyReadInfo.cacheHit ? ' (cache hit)' : ''}
                      {' · '}{companyReadInfo.durationMilliseconds.toFixed(2)} ms
                    </small>
                  )}
                  {query && searchInfo && (
                    <small className="request-info">
                      Arama: {searchInfo.backend || 'bilinmiyor'}
                      {' · '}{searchInfo.durationMilliseconds || '—'} ms
                      {' · '}{searchResults?.items.length ?? 0} sonuç
                    </small>
                  )}
                </div>
                <label className="search"><span>⌕</span><input value={search} onChange={event => { setSearch(event.target.value); setSearchResults(null); setSearchInfo(null) }} placeholder="Şirket ara..." /></label>
                {!query && <button className="secondary refresh-button" onClick={() => loadCompanies(companyPage)}>Yenile</button>}
              </div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>ŞİRKET</th><th>RİSK PUANI</th><th>SON SENKRONİZASYON</th><th></th></tr></thead>
                  <tbody>
                    {visibleCompanies.map(company => (
                      <tr key={company.id}>
                        <td><div className="company"><span>{company.domain[0]?.toUpperCase()}</span><div><strong>{company.domain}</strong><small>ID #{company.id}</small></div></div></td>
                        <td><span className={`risk ${company.score >= 70 ? 'high' : company.score >= 40 ? 'medium' : 'low'}`}>{company.score}</span></td>
                        <td>{company.lastSuccessfulSyncAt ? new Date(company.lastSuccessfulSyncAt).toLocaleString('tr-TR') : 'Henüz yok'}</td>
                        <td><div className="row-actions"><button onClick={() => setModal({ company })} title="Düzenle">✎</button><button onClick={() => deleteCompany(company)} title="Sil">⌫</button></div></td>
                      </tr>
                    ))}
                    {!visibleCompanies.length && <tr><td colSpan="4" className="empty">{searching ? 'Aranıyor...' : 'Kayıt bulunamadı'}</td></tr>}
                  </tbody>
                </table>
              </div>
              {!query && (
                <div className="company-pagination">
                  <button
                    className="secondary"
                    disabled={companyPage <= 1}
                    onClick={() => setCompanyPage(page => Math.max(1, page - 1))}
                  >
                    Önceki
                  </button>
                  <span>{companyPage.toLocaleString('tr-TR')} / {totalCompanyPages.toLocaleString('tr-TR')} sayfa</span>
                  <button
                    className="secondary"
                    disabled={companyPage >= totalCompanyPages}
                    onClick={() => setCompanyPage(page => Math.min(totalCompanyPages, page + 1))}
                  >
                    Sonraki
                  </button>
                </div>
              )}
            </div>
          </section>
        )}

        {tab === 'sync' && (
          <section className="content">
            <div className="sync-grid">
              <div className="card">
                <div className="card-toolbar"><h2>Senkronizasyon işleri</h2></div>
                <div className="job-list">
                  {jobs.map(job => (
                    <button key={job.id} className={selectedJob === job.id ? 'job active' : 'job'} onClick={() => setSelectedJob(job.id)}>
                      <div><span className={`status ${job.status.toLowerCase()}`}></span><div><strong>İş #{job.id}</strong><small>{new Date(job.startedAt).toLocaleString('tr-TR')}</small></div></div>
                      <b>{job.status}</b>
                    </button>
                  ))}
                  {!jobs.length && <div className="empty">Henüz senkronizasyon işi yok</div>}
                </div>
              </div>
              <div className="card errors-card">
                <div className="card-toolbar"><h2>İş hataları</h2>{selectedJob && <small>İş #{selectedJob}</small>}</div>
                <div className="error-list">
                  {errors.map((error, index) => (
                    <article key={`${error.sourceRecordId}-${index}`}>
                      <div><span className={`outcome ${error.outcome.toLowerCase()}`}>{error.outcome}</span><strong>{error.sourceRecordId}</strong></div>
                      <p>{error.errorSummary || 'Açıklama mevcut değil'}</p>
                      {error.outcome !== 'Success' && <button onClick={() => retryRecord(error.sourceRecordId)}>Tekrar dene</button>}
                    </article>
                  ))}
                  {!errors.length && <div className="empty">{selectedJob ? 'Bu iş için hata kaydı yok' : 'Detay için bir iş seçin'}</div>}
                </div>
              </div>
            </div>
          </section>
        )}

        {tab === 'chat' && (
          <section className="chat-layout">
            <div className="chat-card">
              <div className="chat-head"><div className="bot">✦</div><div><strong>Integri Asistan</strong><small>Veritabanı ile canlı bağlantı</small></div></div>
              <div className="messages">
                {chat.map((message, index) => (
                  <div key={index} className={`message ${message.role}`}><p>{message.text}</p></div>
                ))}
                {busy && <div className="message assistant"><p className="typing"><i></i><i></i><i></i></p></div>}
              </div>
              <form className="chat-input" onSubmit={sendChat}>
                <input value={prompt} onChange={event => setPrompt(event.target.value)} placeholder="Bir soru sorun..." />
                <button type="submit" disabled={busy || !prompt.trim()}><span>➤</span></button>
              </form>
            </div>
          </section>
        )}

        {tab === 'backends' && (
          <section className="content">
            <p className="backend-intro">Servisleri çalışma sırasında açıp kapatarak sonuçları karşılaştırın. Değişiklik API yeniden başlatılana kadar geçerlidir.</p>
            <div className="backend-grid">
              <article className="card backend-card">
                <div className="backend-card-head">
                  <span className="stat-icon green">◉</span>
                  <span className={`backend-status ${backends?.redisEnabled ? 'enabled' : 'disabled'}`}>
                    {backends ? (backends.redisEnabled ? 'Açık' : 'Kapalı') : 'Yükleniyor'}
                  </span>
                </div>
                <h2>Redis önbelleği</h2>
                <p>Açıkken şirket sayfaları Redis'te iki dakika önbelleğe alınır. Yenileme satırında cache hit ve süreyi karşılaştırın; kapalıyken SQL Server kullanılır.</p>
                <button
                  className={backends?.redisEnabled ? 'secondary' : 'primary'}
                  disabled={!backends || busy}
                  onClick={() => setBackendEnabled('redis', !backends.redisEnabled)}
                >
                  {busy ? 'Uygulanıyor...' : backends?.redisEnabled ? 'Redis’i kapat' : 'Redis’i aç'}
                </button>
              </article>
              <article className="card backend-card">
                <div className="backend-card-head">
                  <span className="stat-icon blue">⌕</span>
                  <span className={`backend-status ${backends?.elasticsearchEnabled ? 'enabled' : 'disabled'}`}>
                    {backends ? (backends.elasticsearchEnabled ? 'Açık' : 'Kapalı') : 'Yükleniyor'}
                  </span>
                </div>
                <h2>Elasticsearch araması</h2>
                <p>Açıkken arama Elasticsearch indeksini, kapalıyken SQL Server'ı kullanır. Şirket aramasını deneyin; kullanılan motor ve süre liste başlığında görünür.</p>
                <button
                  className={backends?.elasticsearchEnabled ? 'secondary' : 'primary'}
                  disabled={!backends || busy}
                  onClick={() => setBackendEnabled('elasticsearch', !backends.elasticsearchEnabled)}
                >
                  {busy ? 'Uygulanıyor...' : backends?.elasticsearchEnabled ? 'Elasticsearch’ü kapat' : 'Elasticsearch’ü aç'}
                </button>
              </article>
            </div>
          </section>
        )}
      </main>

      {modal && (
        <div className="overlay" onMouseDown={() => setModal(null)}>
          <form className="modal" onSubmit={submitCompany} onMouseDown={event => event.stopPropagation()}>
            <div className="modal-head"><div><small>ŞİRKET BİLGİLERİ</small><h2>{modal.company ? 'Şirketi düzenle' : 'Yeni şirket'}</h2></div><button type="button" onClick={() => setModal(null)}>×</button></div>
            <label>Alan adı<div className="field"><span>◉</span><input name="domain" defaultValue={modal.company?.domain || ''} placeholder="example.com" required /></div></label>
            <label>Risk puanı<div className="field"><span>⚑</span><input name="score" type="number" min="0" max="100" defaultValue={modal.company?.score ?? 50} required /></div></label>
            <div className="modal-actions"><button type="button" className="secondary" onClick={() => setModal(null)}>İptal</button><button type="submit" className="primary" disabled={busy}>{busy ? 'Kaydediliyor...' : 'Kaydet'}</button></div>
          </form>
        </div>
      )}

      {authOpen && (
        <div className="overlay" onMouseDown={() => setAuthOpen(false)}>
          <form className="modal" onSubmit={async event => { event.preventDefault(); try { await login() } catch (error) { notify(error.message) } }} onMouseDown={event => event.stopPropagation()}>
            <div className="modal-head"><div><small>GÜVENLI BAĞLANTI</small><h2>API kimliği</h2></div><button type="button" onClick={() => setAuthOpen(false)}>×</button></div>
            <label>Client ID<input className="plain-input" value={credentials.clientId} onChange={event => setCredentials({ ...credentials, clientId: event.target.value })} /></label>
            <label>Client secret<input className="plain-input" type="password" value={credentials.clientSecret} onChange={event => setCredentials({ ...credentials, clientSecret: event.target.value })} /></label>
            <div className="modal-actions"><button type="button" className="secondary" onClick={() => setAuthOpen(false)}>İptal</button><button type="submit" className="primary">Bağlan</button></div>
          </form>
        </div>
      )}
      {toast && <div className="toast">{toast}</div>}
    </div>
  )
}

export default App
