{ line = $0 }
/^#### AttachPurchaseTracking\(StoreController\)/ { skip = 1; next }
skip == 1 && /^#{2,4} / { skip = 0 }
skip == 1 { next }
{ gsub(/TrackPurchase\([^)]*\)/, "TrackPurchase(MASKED)", line); print line }
