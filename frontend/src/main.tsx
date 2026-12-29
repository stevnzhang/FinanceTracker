import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { BrowserRouter, Route, Routes } from 'react-router'
import './design/tokens.css'
import { AppShell } from './app/AppShell'
import { MorePage } from './app/MorePage'
import { DesignPage } from './design/DesignPage'
import { LoginPage } from './features/auth/LoginPage'
import { RequireSession } from './features/auth/RequireSession'
import { SettingsPage } from './features/settings/SettingsPage'
import { AccountsPage } from './features/accounts/AccountsPage'
import { HomePage } from './features/home/HomePage'
import { InboxPage } from './features/inbox/InboxPage'
import { RecurringPage } from './features/recurring/RecurringPage'
import { ReviewPage } from './features/review/ReviewPage'
import { SpendingPage } from './features/spending/SpendingPage'
import { TransactionsPage } from './features/transactions/TransactionsPage'
import { BudgetPage } from './features/budgets/BudgetPage'
import { ToastProvider } from './design/Toast'
import { Tooltips } from './design/Tooltips'

const queryClient = new QueryClient()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <BrowserRouter>
          <Routes>
            <Route path="login" element={<LoginPage />} />
            <Route element={<RequireSession><AppShell /></RequireSession>}>
              <Route index element={<HomePage />} />
              <Route path="transactions" element={<TransactionsPage />} />
              <Route path="spending" element={<SpendingPage />} />
              <Route path="inbox" element={<InboxPage />} />
              <Route path="more" element={<MorePage />} />
              <Route path="review" element={<ReviewPage />} />
              <Route path="recurring" element={<RecurringPage />} />
              <Route path="budget" element={<BudgetPage />} />
              <Route path="accounts" element={<AccountsPage />} />
              <Route path="accounts/:accountId" element={<AccountsPage />} />
              <Route path="settings" element={<SettingsPage />} />
              <Route path="settings/:section" element={<SettingsPage />} />
            </Route>
            {/* Hidden reference: every component in every state */}
            <Route path="design" element={<RequireSession><DesignPage /></RequireSession>} />
          </Routes>
        </BrowserRouter>
      </ToastProvider>
      <Tooltips />
    </QueryClientProvider>
  </StrictMode>,
)
