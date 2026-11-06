// Read-only visual check: compiled Razor, shipped assets, and saved campus data.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http'),https=require('node:https');
const root=path.resolve(__dirname,'../..'),web=path.join(root,'wwwroot'),tmp=os.tmpdir();
const markers=JSON.parse(fs.readFileSync(path.join(tmp,'unisphere-campus-markers.json'),'utf8'));
http.createServer((req,res)=>{
 const url=new URL(req.url,'http://127.0.0.1'),culture=url.searchParams.get('culture')==='ar'?'ar':'en';
 const reply=(data,type='text/html; charset=utf-8')=>{res.setHeader('Content-Type',type);res.end(data);};
 if(req.method!=='GET'){res.writeHead(405).end();return;}
 if(url.pathname==='/'){
  const width=Number(url.searchParams.get('width'));
  if(width>=320&&width<=900){const inner=new URL(url);inner.searchParams.delete('width');reply('<!doctype html><meta charset="utf-8"><title>Campus map responsive check</title><body style="margin:0;background:#e8edf5"><iframe title="Campus map '+width+'px" src="'+inner.pathname+inner.search+'" style="display:block;width:'+width+'px;max-width:100%;height:1000px;border:0;margin:auto"></iframe>');return;}
  let html=fs.readFileSync(path.join(tmp,'unisphere-ui-render',culture+'-Student-Campus-Map.html'),'utf8');
  const destination=url.searchParams.get('destination');if(/^building-\d+$/.test(destination||''))html=html.replace('data-destination=""','data-destination="'+destination+'"');
  html=html.replace('<head>','<head><script>localStorage.setItem("theme","'+(url.searchParams.get('theme')==='dark'?'dark':'light')+'");<\/script>');
  reply(html);return;
 }
 if(url.pathname==='/Campus/Markers'){reply(JSON.stringify(markers[culture]),'application/json');return;}
 if(url.pathname==='/Campus/Destination'){const b=markers[culture].find(b=>b.key===url.searchParams.get('key'));if(!b){res.writeHead(404).end();return;}reply(JSON.stringify(b),'application/json');return;}
 if(['/CampusPaths/List','/CampusRouting/Starts','/CampusRouting/Route','/Campus/RoomGuidance'].includes(url.pathname)){
  const upstream=https.get('https://localhost:7261'+url.pathname+url.search,{rejectUnauthorized:false,headers:{'Accept-Language':culture}},r=>{res.writeHead(r.statusCode,{'Content-Type':'application/json'});r.pipe(res);});upstream.on('error',()=>res.writeHead(502).end());return;
 }
 if(url.pathname==='/MaintenanceNotifications/Count'){reply('{"count":0}','application/json');return;}
 const file=path.resolve(web,'.'+decodeURIComponent(url.pathname));
 if(!file.startsWith(web+path.sep)||!fs.existsSync(file)||!fs.statSync(file).isFile()){res.writeHead(404).end();return;}
 reply(fs.readFileSync(file),({'.css':'text/css','.js':'text/javascript','.jpg':'image/jpeg','.jpeg':'image/jpeg','.png':'image/png','.webp':'image/webp','.woff2':'font/woff2'})[path.extname(file)]||'application/octet-stream');
}).listen(5189,'127.0.0.1',()=>console.log('Campus marker preview: http://127.0.0.1:5189/?destination=building-1'));
