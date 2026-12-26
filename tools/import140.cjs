'use strict';
// Run from the project root. Only import the verified visual/controller section.
const fs=require('fs'),crypto=require('crypto');
function digest(data){return crypto.createHash('sha256').update(data).digest('hex')}
const source=fs.readFileSync(process.argv[2]);
if(digest(source)!=='bc3184bbf91a544bdbc100ecf6ad12ddbe94932d9f0be573cea7cce19ef3510f')throw Error('Different website revision. Review before updating.');
const s=source.toString('utf8');
const core=s.slice(0,s.indexOf(';const JV',s.indexOf('.CatController=')))+'})();';
if(digest(core)!=='2c2d57ab591891f6a0328d32de7f229b0814efbb0c155da6fdfa8cc1cc41c836')throw Error('Invalid core');
fs.writeFileSync('web/core-v1.4.0.js',core);
