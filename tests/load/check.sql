-- Testten sonraki veri kontrolü. "sorunlu" sütununun her satırda 0 olması gerekir.
SELECT 'Kapanmış adisyonda ödenen ile toplam farklı' AS kontrol, count(*) AS sorunlu
FROM bills b
WHERE b.status = 'Closed'
  AND (SELECT coalesce(sum(i.unit_price * i.quantity), 0) FROM order_items i JOIN orders o ON o.id = i.order_id
       WHERE i.bill_id = b.id AND o.status = 'Approved' AND NOT i.is_cancelled)
   <> (SELECT coalesce(sum(p.amount), 0) FROM payments p WHERE p.bill_id = b.id AND p.cancelled_at IS NULL)
UNION ALL
SELECT 'Kalan tutarı eksi olan adisyon', count(*)
FROM bills b
WHERE (SELECT coalesce(sum(i.unit_price * i.quantity), 0) FROM order_items i JOIN orders o ON o.id = i.order_id
       WHERE i.bill_id = b.id AND o.status = 'Approved' AND NOT i.is_cancelled)
    < (SELECT coalesce(sum(p.amount), 0) FROM payments p WHERE p.bill_id = b.id AND p.cancelled_at IS NULL)
UNION ALL
SELECT 'Birden fazla açık adisyonu olan masa', count(*)
FROM (SELECT table_id FROM bills WHERE status = 'Open' GROUP BY table_id HAVING count(*) > 1) t
UNION ALL
SELECT 'Aynı anahtarla birden fazla sipariş', count(*)
FROM (SELECT idempotency_key FROM orders GROUP BY idempotency_key HAVING count(*) > 1) t
UNION ALL
SELECT 'Aynı anahtarla birden fazla ödeme', count(*)
FROM (SELECT idempotency_key FROM payments WHERE idempotency_key IS NOT NULL GROUP BY idempotency_key HAVING count(*) > 1) t
UNION ALL
SELECT 'Satırı olmayan sipariş', count(*)
FROM orders o WHERE NOT EXISTS (SELECT 1 FROM order_items i WHERE i.order_id = o.id)
UNION ALL
SELECT 'Mutfak fişi tam bir tane olmayan onaylı sipariş', count(*)
FROM orders o
WHERE o.status = 'Approved' AND (SELECT count(*) FROM print_jobs j WHERE j.order_id = o.id AND j.type = 'New') <> 1;

-- Her çalıştırmanın kaydedilen sipariş sayısı; k6'nın "gönderilen" ve "kaydedilen" sayılarıyla karşılaştırılır.
SELECT split_part(customer_note, '|', 1) AS calistirma, count(*) AS siparis,
       count(*) FILTER (WHERE o.status = 'Approved') AS onayli, count(*) FILTER (WHERE b.status = 'Closed') AS odenmis
FROM orders o JOIN bills b ON b.id = o.bill_id
WHERE customer_note LIKE 'k6-%'
GROUP BY 1 ORDER BY 1;
