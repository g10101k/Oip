import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Product } from '../../api/product';
import { firstValueFrom } from 'rxjs';

@Injectable()
export class ProductService {
  private readonly http = inject(HttpClient);

  async getProductsSmall(): Promise<Product[]> {
    const response = await firstValueFrom(this.http.get<{ data: Product[] }>('assets/demo/data/products-small.json'));
    return response.data;
  }
}
