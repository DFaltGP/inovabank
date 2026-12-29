import type { AccountResponse, BalanceReadModel } from '$lib/types/api';

export type ThemeMode = 'light' | 'dark';

const STORAGE_KEYS = {
	accountId: 'inovabank.accountId',
	hideBalance: 'inovabank.hideBalance',
	theme: 'inovabank.theme'
} as const;

function readStorage(key: string): string | null {
	if (typeof window === 'undefined') return null;
	try {
		return window.localStorage.getItem(key);
	} catch {
		return null;
	}
}

function writeStorage(key: string, value: string | null): void {
	if (typeof window === 'undefined') return;
	try {
		if (value === null) {
			window.localStorage.removeItem(key);
		} else {
			window.localStorage.setItem(key, value);
		}
	} catch {
		// Ignora erros de armazenamento (modo privado/quota)
	}
}

function applyThemeToDocument(theme: ThemeMode): void {
	if (typeof document === 'undefined') return;
	const root = document.documentElement;
	root.dataset.theme = theme;
	root.classList.toggle('dark', theme === 'dark');
}

class AccountStore {
	accountId = $state<string | null>(null);
	account = $state<AccountResponse | null>(null);
	balance = $state<BalanceReadModel | null>(null);
	hideBalance = $state<boolean>(false);
	theme = $state<ThemeMode>('light');
	private initialized = false;

	init(): void {
		if (this.initialized || typeof window === 'undefined') return;
		this.initialized = true;

		const storedAccountId = readStorage(STORAGE_KEYS.accountId);
		if (storedAccountId) {
			this.accountId = storedAccountId;
		}

		this.hideBalance = readStorage(STORAGE_KEYS.hideBalance) === 'true';

		const storedTheme = readStorage(STORAGE_KEYS.theme);
		this.theme = storedTheme === 'dark' ? 'dark' : 'light';
		applyThemeToDocument(this.theme);
	}

	setAccountId(id: string | null): void {
		this.accountId = id;
		writeStorage(STORAGE_KEYS.accountId, id);
		if (!id) {
			this.account = null;
			this.balance = null;
		}
	}

	setAccount(account: AccountResponse | null): void {
		this.account = account;
		if (account) {
			this.accountId = account.id;
			writeStorage(STORAGE_KEYS.accountId, account.id);
		}
	}

	setBalance(balance: BalanceReadModel | null): void {
		this.balance = balance;
	}

	toggleHideBalance(): void {
		this.hideBalance = !this.hideBalance;
		writeStorage(STORAGE_KEYS.hideBalance, String(this.hideBalance));
	}

	setTheme(theme: ThemeMode): void {
		this.theme = theme;
		writeStorage(STORAGE_KEYS.theme, theme);
		applyThemeToDocument(theme);
	}

	toggleTheme(): void {
		this.setTheme(this.theme === 'light' ? 'dark' : 'light');
	}

	clearAccount(): void {
		this.setAccountId(null);
	}
}

export const accountStore = new AccountStore();
