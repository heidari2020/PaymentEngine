import http from 'k6/http';
import { check } from 'k6';

const baseUrl = __ENV.BASE_URL || 'http://localhost:5000';
const fromAccount = __ENV.FROM_ACCOUNT || 'DE1234567890';
const toAccount = __ENV.TO_ACCOUNT || 'DE0987654321';
const amount = Number(__ENV.AMOUNT || 5);

function generateGuid() {
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    const v = c === 'x' ? r : (r & 0x3) | 0x8;
    return v.toString(16);
  });
}

const idempotencyKey = __ENV.IDEMPOTENCY_KEY || generateGuid();

export const options = {
  vus: 10,
  iterations: 10,
};

export function setup() {
  const res = http.get(`${baseUrl}/api/accounts`);
  check(res, { 'accounts fetched': (r) => r.status === 200 });

  const accounts = res.json();
  const source = accounts.find((a) => a.iban === fromAccount);
  const target = accounts.find((a) => a.iban === toAccount);

  if (!source || !target) {
    throw new Error('Test accounts not found');
  }

  return {
    sourceBefore: Number(source.balance),
    targetBefore: Number(target.balance),
  };
}

export default function () {
  const res = http.post(
    `${baseUrl}/api/payments`,
    JSON.stringify({
      fromAccount,
      toAccount,
      amount,
      reason: 'Concurrent retry test',
    }),
    {
      headers: {
        'Content-Type': 'application/json',
        'Idempotency-Key': idempotencyKey,
      },
    }
  );

  check(res, {
    'expected status': (r) => r.status === 200 || r.status === 409,
    'has correlation id': (r) => Boolean(r.headers['X-Correlation-ID'] || r.headers['X-Correlation-Id']),
  });

  if (res.status !== 200 && res.status !== 409) {
    console.log(`POST failed -> status=${res.status}, body=${res.body}`);
  }
}

export function teardown(data) {
  const res = http.get(`${baseUrl}/api/accounts`);
  const accounts = res.json();

  const sourceAfter = Number(accounts.find((a) => a.iban === fromAccount).balance);
  const targetAfter = Number(accounts.find((a) => a.iban === toAccount).balance);
  const expectedSource = Number((data.sourceBefore - amount).toFixed(2));

  console.log(`Key: ${idempotencyKey}`);
  console.log(`Source: ${data.sourceBefore} -> ${sourceAfter} (expected: ${expectedSource})`);
  console.log(`Target: ${data.targetBefore} -> ${targetAfter}`);

  if (sourceAfter !== expectedSource) {
    console.error('Possible race condition: balance changed more than once');
  }
}
