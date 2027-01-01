import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ProductService } from './product.service';

describe('ProductService', () => {
  let http: HttpTestingController;
  let service: ProductService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [ProductService, provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(ProductService);
  });

  afterEach(() => http.verify());

  it('unwraps the product list from the response', async () => {
    const products = service.getProductsSmall();
    const data = [{ name: 'Bamboo Watch', price: 65 }];
    http.expectOne({ method: 'GET', url: 'assets/demo/data/products-small.json' }).flush({ data });
    expect(await products).toEqual(data);
  });

  it('propagates a failed request to the caller', async () => {
    const products = service.getProductsSmall();
    http.expectOne('assets/demo/data/products-small.json').flush(null, { status: 404, statusText: 'Not Found' });
    await expectAsync(products).toBeRejectedWith(jasmine.objectContaining({ status: 404 }));
  });
});
