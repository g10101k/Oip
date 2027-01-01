import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RecentSalesWidgetComponent } from './recent-sales-widget.component';

describe('RecentSalesWidgetComponent', () => {
  it('loads the product list and renders the sales table', async () => {
    TestBed.configureTestingModule({
      imports: [RecentSalesWidgetComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    const fixture = TestBed.createComponent(RecentSalesWidgetComponent);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('assets/demo/data/products-small.json').flush({
      data: [{ name: 'Bamboo Watch', price: 65, image: 'bamboo-watch.jpg' }]
    });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Bamboo Watch');
    http.verify();
  });
});
