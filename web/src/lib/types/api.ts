export interface ApiResponse<T> {
	success: boolean;
	data: T | null;
	error: string | null;
}

export interface PagedResult<T> {
	items: T[];
	pagina: number;
	tamanhoPagina: number;
	totalRegistros: number;
	totalPaginas: number;
	temProximaPagina: boolean;
	temPaginaAnterior: boolean;
}

export type AccountStatus = 'Ativa' | 'Bloqueada' | 'Encerrada';

export interface AccountResponse {
	id: string;
	cnpj: string;
	razaoSocial: string;
	agencia: string;
	balance: number;
	status: AccountStatus | number | string;
	imagemDocumentoPath: string;
}

export interface BalanceReadModel {
	accountId: string;
	saldo: number;
}

export interface StatementReadModel {
	id: string;
	valor: number;
	tipo: string;
	descricao: string;
	data: string;
	category: string;
}

export interface PresignedUrlResponse {
	uploadUrl: string;
	fileKey: string;
}

export type KycVerdict = 'Approved' | 'NeedsReview' | 'Rejected';

export interface DocumentValidationResult {
	verdict: KycVerdict | number;
	documentType: string | null;
	reasons: string[];
	summary: string | null;
}

export interface OpenAccountRequest {
	cnpj: string;
	agencia: string;
	imagemDocumento: string;
}

export interface GenerateUploadUrlRequest {
	fileName: string;
	contentType: string;
}

export interface ValidateDocumentRequest {
	fileKey: string;
	cnpj: string;
	razaoSocial: string;
}

export interface StatementFilters {
	dataInicio?: string;
	dataFim?: string;
	tipo?: string;
	pagina?: number;
	tamanhoPagina?: number;
}

export interface ChangeStatusRequest {
	status: AccountStatus | string;
}

export interface MoneyTransactionRequest {
	valor: number;
	moeda?: string;
	descricao: string;
	idempotencyKey?: string;
}

export interface TransferRequest extends MoneyTransactionRequest {
	contaDestinoId: string;
}

export function normalizeKycVerdict(verdict: KycVerdict | number | string): KycVerdict {
	if (verdict === 0 || verdict === 'Approved') return 'Approved';
	if (verdict === 1 || verdict === 'NeedsReview') return 'NeedsReview';
	return 'Rejected';
}

export function normalizeAccountStatus(status: AccountStatus | number | string): AccountStatus {
	if (status === 1 || status === 'Ativa' || status === 'Active') return 'Ativa';
	if (status === 2 || status === 'Bloqueada' || status === 'Blocked') return 'Bloqueada';
	return 'Encerrada';
}
