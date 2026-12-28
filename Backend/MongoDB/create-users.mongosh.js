// Run with mongosh from this directory against the intended database.
// Creates a NEW users collection; intentionally does not alter existing users.
const fs = require('fs');
const schema = JSON.parse(fs.readFileSync('users.schema.json', 'utf8'));
db.createCollection('users', {
  validator: { $jsonSchema: schema },
  validationLevel: 'strict',
  validationAction: 'error'
});
