import { env } from '$env/dynamic/public';
import type {
	AccountResponse,
	ApiResponse,
	BalanceReadModel,
	ChangeStatusRequest,
	DocumentValidationResult,
	GenerateUploadUrlRequest,
	MoneyTransactionRequest,
	OpenAccountRequest,
	PagedResult,
	PresignedUrlResponse,
	StatementFilters,
	StatementReadModel,
	TransferRequest,
	ValidateDocumentRequest
} from '$lib/types/api';

const DEFAULT_API_BASE_URL = 'http://localhost:8080/api/v1';

export class ApiError extends Error {
	readonly status: number;

	constructor(message: string, status: number) {
		super(message);
		this.name = 'ApiError';
		this.status = status;
	}
}

export function getApiBaseUrl(): string {
	const configured = env.PUBLIC_API_BASE_URL?.trim();
	const base = configured && configured.length > 0 ? configured : DEFAULT_API_BASE_URL;
	return base.replace(/\/+$/, '');
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
	const url = `${getApiBaseUrl()}${path}`;
	const headers = new Headers(init.headers);

	if (init.body !== undefined && !headers.has('Content-Type')) {
		headers.set('Content-Type', 'application/json');
	}

	const response = await fetch(url, {
		...init,
		headers
	});

	if (response.status === 204) {
		return undefined as T;
	}

	let payload: ApiResponse<T> | null = null;
	const contentType = response.headers.get('content-type') ?? '';
	if (contentType.includes('application/json')) {
		try {
			payload = (await response.json()) as ApiResponse<T>;
		} catch {
			payload = null;
		}
	}

	if (!response.ok || (payload && payload.success === false)) {
		const message =
			payload?.error || `Falha na requisição (${response.status} ${response.statusText})`;
		throw new ApiError(message, response.status);
	}

	if (payload && 'data' in payload) {
		return payload.data as T;
	}

	return undefined as T;
}

function createIdempotencyKey(provided?: string): string {
	if (provided && provided.trim().length > 0) {
		return provided;
	}
	return crypto.randomUUID();
}

export async function generateUploadUrl(
	payload: GenerateUploadUrlRequest
): Promise<PresignedUrlResponse> {
	return request<PresignedUrlResponse>('/documents/upload-url', {
		method: 'POST',
		body: JSON.stringify(payload)
	});
}

export async function uploadFileToPresignedUrl(
	uploadUrl: string,
	file: File | Blob,
	contentType?: string
): Promise<void> {
	const headers = new Headers();
	const resolvedType = contentType || (file instanceof File ? file.type : '') || 'application/octet-stream';
	headers.set('Content-Type', resolvedType);

	const response = await fetch(uploadUrl, {
		method: 'PUT',
		headers,
		body: file
	});

	if (!response.ok) {
		throw new ApiError(`Falha ao enviar arquivo (${response.status})`, response.status);
	}
}

export async function validateDocument(
	payload: ValidateDocumentRequest
): Promise<DocumentValidationResult> {
	return request<DocumentValidationResult>('/documents/validate', {
		method: 'POST',
		body: JSON.stringify(payload)
	});
}

export async function openAccount(payload: OpenAccountRequest): Promise<string> {
	return request<string>('/accounts', {
		method: 'POST',
		body: JSON.stringify(payload)
	});
}

export async function getAccountById(id: string): Promise<AccountResponse> {
	return request<AccountResponse>(`/accounts/${encodeURIComponent(id)}`);
}

export async function getAccountByCnpj(cnpj: string): Promise<AccountResponse> {
	const digits = cnpj.replace(/\D/g, '');
	return request<AccountResponse>(`/accounts/cnpj/${encodeURIComponent(digits)}`);
}

export async function getBalance(id: string): Promise<BalanceReadModel> {
	return request<BalanceReadModel>(`/accounts/${encodeURIComponent(id)}/balance`);
}

export async function getStatement(
	id: string,
	filters: StatementFilters = {}
): Promise<PagedResult<StatementReadModel>> {
	const params = new URLSearchParams();
	if (filters.dataInicio) params.set('dataInicio', filters.dataInicio);
	if (filters.dataFim) params.set('dataFim', filters.dataFim);
	if (filters.tipo) params.set('tipo', filters.tipo);
	if (filters.pagina !== undefined) params.set('pagina', String(filters.pagina));
	if (filters.tamanhoPagina !== undefined) {
		params.set('tamanhoPagina', String(filters.tamanhoPagina));
	}

	const query = params.toString();
	const suffix = query ? `?${query}` : '';
	return request<PagedResult<StatementReadModel>>(
		`/accounts/${encodeURIComponent(id)}/statement${suffix}`
	);
}

export async function changeStatus(id: string, payload: ChangeStatusRequest): Promise<void> {
	return request<void>(`/accounts/${encodeURIComponent(id)}/status`, {
		method: 'PATCH',
		body: JSON.stringify(payload)
	});
}

export async function closeAccount(id: string): Promise<void> {
	return request<void>(`/accounts/${encodeURIComponent(id)}`, {
		method: 'DELETE'
	});
}

export async function deposit(id: string, payload: MoneyTransactionRequest): Promise<void> {
	return request<void>(`/accounts/${encodeURIComponent(id)}/deposit`, {
		method: 'POST',
		body: JSON.stringify({
			idempotencyKey: createIdempotencyKey(payload.idempotencyKey),
			valor: payload.valor,
			moeda: payload.moeda ?? 'BRL',
			descricao: payload.descricao
		})
	});
}

export async function withdraw(id: string, payload: MoneyTransactionRequest): Promise<void> {
	return request<void>(`/accounts/${encodeURIComponent(id)}/withdraw`, {
		method: 'POST',
		body: JSON.stringify({
			idempotencyKey: createIdempotencyKey(payload.idempotencyKey),
			valor: payload.valor,
			moeda: payload.moeda ?? 'BRL',
			descricao: payload.descricao
		})
	});
}

export async function transfer(id: string, payload: TransferRequest): Promise<void> {
	return request<void>(`/accounts/${encodeURIComponent(id)}/transfer`, {
		method: 'POST',
		body: JSON.stringify({
			idempotencyKey: createIdempotencyKey(payload.idempotencyKey),
			contaDestinoId: payload.contaDestinoId,
			valor: payload.valor,
			moeda: payload.moeda ?? 'BRL',
			descricao: payload.descricao
		})
	});
}

export const apiClient = {
	getApiBaseUrl,
	generateUploadUrl,
	uploadFileToPresignedUrl,
	validateDocument,
	openAccount,
	getAccountById,
	getAccountByCnpj,
	getBalance,
	getStatement,
	changeStatus,
	closeAccount,
	deposit,
	withdraw,
	transfer
};
