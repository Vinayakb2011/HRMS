import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { Api } from './api';
import { FieldOption } from './constants';
import { ChargeTypeResponse, HotelResponse, PagedResult, RentalAgreementResponse, TenantResponse } from './models';

/** Option lists for selects (the API caps page size at 200). */
@Injectable({ providedIn: 'root' })
export class Lookups {
  private readonly api = inject(Api);

  hotels(activeOnly = true): Observable<FieldOption[]> {
    return this.api
      .get<PagedResult<HotelResponse>>('hotels', { pageSize: 200, isActive: activeOnly ? true : null })
      .pipe(map((result) => result.items.map((hotel) => ({ value: hotel.id, label: `${hotel.displayName} (${hotel.hotelCode})` }))));
  }

  tenants(activeOnly = true): Observable<FieldOption[]> {
    return this.api
      .get<PagedResult<TenantResponse>>('tenants', { pageSize: 200, isActive: activeOnly ? true : null })
      .pipe(map((result) => result.items.map((tenant) => ({ value: tenant.id, label: `${tenant.displayName} (${tenant.tenantCode})` }))));
  }

  agreements(tenantId: string): Observable<FieldOption[]> {
    return this.api
      .get<PagedResult<RentalAgreementResponse>>('rental-agreements', { pageSize: 200, tenantId })
      .pipe(map((result) => result.items.map((agreement) => ({ value: agreement.id, label: `${agreement.agreementNumber} - ${agreement.shopOrUnitNumber}` }))));
  }

  chargeTypes(): Observable<ChargeTypeResponse[]> {
    return this.api.get<ChargeTypeResponse[]>('charge-types', { isActive: true });
  }
}
