import {setPriority,getPriority,constants} from 'node:os';
setPriority(constants.priority.PRIORITY_BELOW_NORMAL);
console.error('worker',process.pid,'priority',getPriority());
process.on('exit',()=>console.error('peak MiB',(process.resourceUsage().maxRSS/1024).toFixed(1),'elapsed', process.uptime().toFixed(2)));
