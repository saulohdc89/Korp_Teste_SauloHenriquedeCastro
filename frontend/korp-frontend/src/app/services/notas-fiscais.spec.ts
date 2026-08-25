import { TestBed } from '@angular/core/testing';
import { NotasFiscais } from './notas-fiscais';

describe('NotasFiscais', () => {
  let service: NotasFiscais;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(NotasFiscais);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
